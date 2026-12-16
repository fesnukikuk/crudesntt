using System.ComponentModel.DataAnnotations; // Library bawaan .NET untuk validasi otomatis oleh atribut [ApiController]

namespace crudesnt.DTOs; // Namespace khusus DTO (kontrak JSON antara Frontend dan Backend)

// DTO keluar untuk menampilkan 1 item tugas (menyembunyikan data internal seperti User navigation property)
public record TaskResponseDto(
    int Id,
    string Title,
    string? Description,
    bool IsCompleted,
    DateTime CreatedAt);

// DTO masuk untuk POST /api/v1/tasks (mencegah serangan Overposting karena UserId/Id tidak ada di sini)
public class CreateTaskDto
{
    [Required(ErrorMessage = "Judul tugas wajib diisi.")] // Validasi wajib isi
    [StringLength(120, MinimumLength = 2, ErrorMessage = "Judul tugas harus 2-120 karakter.")] // Batasi panjang judul
    public string Title { get; set; } = string.Empty;

    [StringLength(500, ErrorMessage = "Deskripsi maksimal 500 karakter.")] // Deskripsi opsional dengan batas aman
    public string? Description { get; set; }
}

// DTO masuk untuk PUT /api/v1/tasks/{id}
public class UpdateTaskDto
{
    [Required(ErrorMessage = "Judul tugas wajib diisi.")]
    [StringLength(120, MinimumLength = 2, ErrorMessage = "Judul tugas harus 2-120 karakter.")]
    public string Title { get; set; } = string.Empty;

    [StringLength(500, ErrorMessage = "Deskripsi maksimal 500 karakter.")]
    public string? Description { get; set; }

    public bool IsCompleted { get; set; } // Mengizinkan frontend mengubah status selesai / belum selesai
}

// Wrapper untuk respons Pagination agar frontend tahu total halaman & total data
public record PagedResponse<T>(
    IReadOnlyList<T> Items, // Daftar data pada halaman aktif
    int Page,               // Nomor halaman saat ini (mulai dari 1)
    int PageSize,           // Jumlah maksimal item per halaman
    int TotalCount,         // Total seluruh data yang cocok di database
    int TotalPages);        // Total jumlah halaman yang tersedia
