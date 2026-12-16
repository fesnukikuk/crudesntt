using Microsoft.AspNetCore.Authorization; // Atribut [Authorize(Policy = ...)] untuk menegakkan aturan 3 akun Microsoft
using Microsoft.AspNetCore.Mvc;           // Tech stack ASP.NET Core Web API Controller & ActionResult<T>
using Microsoft.EntityFrameworkCore;      // Tech stack EF Core LINQ async (AsNoTracking, ToListAsync, EF.Functions.Like)
using crudesnt.Auth;
using crudesnt.Data;
using crudesnt.DTOs;
using crudesnt.Models;
 
namespace crudesnt.Controllers;

[ApiController] // Validasi DTO otomatis (400 Bad Request) & inferensi sumber parameter ([FromBody]/[FromRoute])
[Authorize(Policy = AllowedMicrosoftUserRequirement.PolicyName)] // Wajib login Microsoft DAN masuk daftar 3 user diizinkan!
[Route("api/v1/[controller]")] // API Versioning: URL endpoint adalah /api/v1/tasks
public class TasksController : ControllerBase
{
    private readonly AppDbContext _context; // Jembatan database EF Core yang di-inject oleh DI Container

    public TasksController(AppDbContext context)
    {
        _context = context;
    }

    // Mengambil Microsoft Object ID ("oid"/"sub") dari sesi Cookie terverifikasi (BUKAN dari input body user)
    private string? GetCurrentUserId() => MicrosoftClaimsHelper.GetUserId(User);

    // Memastikan baris User Microsoft ada di tabel Users sebelum INSERT TaskItem (mencegah FK error bila DB baru di-reset)
    private async Task EnsureUserRecordAsync(string userId, CancellationToken ct)
    {
        var exists = await _context.Users.AnyAsync(u => u.Id == userId, ct);
        if (exists) return;

        var email = MicrosoftClaimsHelper.GetEmail(User) ?? $"{userId}@microsoft.local";
        var fullName = MicrosoftClaimsHelper.GetFullName(User);

        _context.Users.Add(new User
        {
            Id = userId,
            Email = email,
            FullName = fullName,
            CreatedAt = DateTime.UtcNow,
            LastLoginAt = DateTime.UtcNow
        });
        await _context.SaveChangesAsync(ct);
    }

    // GET /api/v1/tasks?search=...&isCompleted=false&page=1&pageSize=10
    [HttpGet]
    public async Task<ActionResult<PagedResponse<TaskResponseDto>>> GetAll(
        [FromQuery] string? search,         // Filter pencarian judul opsional dari query string
        [FromQuery] bool? isCompleted,      // Filter status selesai opsional (true / false / kosong=semua)
        [FromQuery] int page = 1,           // Nomor halaman default 1
        [FromQuery] int pageSize = 10,      // Jumlah item per halaman default 10
        CancellationToken ct = default)     // Membatalkan query SQL otomatis jika client menutup koneksi
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        page = Math.Max(1, page);                 // Lindungi dari page <= 0
        pageSize = Math.Clamp(pageSize, 1, 100);  // Standar industri: cegah client meminta jutaan baris sekaligus

        var query = _context.Tasks
            .AsNoTracking()                       // Optimasi EF Core: lebih cepat & hemat RAM untuk query baca-saja
            .Where(t => t.UserId == userId);      // Anti-BOLA/IDOR: masing-masing dari 3 user hanya melihat tugas miliknya

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(t => EF.Functions.Like(t.Title, $"%{term}%")); // Pencarian case-insensitive di SQLite/SQL
        }

        if (isCompleted.HasValue)
        {
            query = query.Where(t => t.IsCompleted == isCompleted.Value); // Filter status selesai jika dipilih user
        }

        var totalCount = await query.CountAsync(ct); // Hitung total data cocok untuk metadata pagination

        // SQL Projection (.Select sebelum ToListAsync): hanya menarik kolom yang diperlukan, bukan SELECT *
        var items = await query
            .OrderByDescending(t => t.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new TaskResponseDto(t.Id, t.Title, t.Description, t.IsCompleted, t.CreatedAt))
            .ToListAsync(ct);

        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        return Ok(new PagedResponse<TaskResponseDto>(items, page, pageSize, totalCount, totalPages)); // HTTP 200 OK
    }

    // GET /api/v1/tasks/5 — Ambil detail 1 tugas milik user Microsoft yang sedang login
    [HttpGet("{id:int}")] // Route constraint ":int" menolak URL non-angka sejak tahap routing
    public async Task<ActionResult<TaskResponseDto>> GetById(int id, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var task = await _context.Tasks
            .AsNoTracking()
            .Where(t => t.Id == id && t.UserId == userId) // Anti-BOLA: pastikan Id dan UserId cocok!
            .Select(t => new TaskResponseDto(t.Id, t.Title, t.Description, t.IsCompleted, t.CreatedAt))
            .FirstOrDefaultAsync(ct);

        if (task is null) return NotFound(); // Kembalikan 404 (tidak membocorkan apakah ID tersebut milik user lain)

        return Ok(task); // HTTP 200 OK
    }

    // POST /api/v1/tasks — Tambah tugas baru (wajib menyertakan Cookie sesi + header Anti-CSRF "X-CSRF: 1")
    [HttpPost]
    public async Task<ActionResult<TaskResponseDto>> Create(CreateTaskDto dto, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        await EnsureUserRecordAsync(userId, ct); // Pastikan profil User Microsoft sudah tersimpan di tabel Users

        var entity = new TaskItem // Mapping manual DTO -> Entity (aman dari celah Overposting)
        {
            Title = dto.Title.Trim(),
            Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim(),
            UserId = userId // Pemilik SELALU diambil dari sesi Microsoft terverifikasi
        };

        _context.Tasks.Add(entity);          // Tandai data baru untuk INSERT
        await _context.SaveChangesAsync(ct); // Simpan ke database

        var response = new TaskResponseDto(entity.Id, entity.Title, entity.Description, entity.IsCompleted, entity.CreatedAt);

        // Standar REST: kembalikan HTTP 201 Created + header Location menunjuk ke GET /api/v1/tasks/{id}
        return CreatedAtAction(nameof(GetById), new { id = entity.Id }, response);
    }

    // PUT /api/v1/tasks/5 — Perbarui judul, deskripsi, dan status selesai
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, UpdateTaskDto dto, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        // Di sini TIDAK memakai AsNoTracking karena EF Core perlu melacak perubahan untuk perintah SQL UPDATE
        var task = await _context.Tasks
            .FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId, ct); // Anti-BOLA: pastikan pemiliknya sah

        if (task is null) return NotFound(); // HTTP 404 jika tidak ditemukan atau bukan milik user ini

        task.Title = dto.Title.Trim();
        task.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
        task.IsCompleted = dto.IsCompleted;

        await _context.SaveChangesAsync(ct); // EF Core otomatis mengirim SQL UPDATE hanya pada kolom yang berubah
        return NoContent(); // Standar REST: HTTP 204 No Content untuk update sukses tanpa body tambahan
    }

    // DELETE /api/v1/tasks/5 — Hapus tugas milik user Microsoft yang sedang login
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var task = await _context.Tasks
            .FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId, ct); // Anti-BOLA: cegah user lain menghapus data ini

        if (task is null) return NotFound(); // HTTP 404

        _context.Tasks.Remove(task);         // Tandai untuk DELETE
        await _context.SaveChangesAsync(ct); // Eksekusi SQL DELETE
        return NoContent();                  // Standar REST: HTTP 204 No Content
    }
}
