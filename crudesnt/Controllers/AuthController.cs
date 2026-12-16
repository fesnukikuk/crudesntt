using System.Security.Claims;                            // Untuk membentuk klaim sesi simulasi Development
using Microsoft.AspNetCore.Authentication;               // Untuk Challenge (redirect ke Microsoft), SignIn & SignOut Cookie
using Microsoft.AspNetCore.Authentication.Cookies;       // Skema Cookie BFF lokal
using Microsoft.AspNetCore.Authentication.OpenIdConnect; // Skema OpenID Connect Microsoft Entra ID
using Microsoft.AspNetCore.Authorization;                // Atribut [Authorize] & [AllowAnonymous]
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using crudesnt.Auth;
using crudesnt.Data;
using crudesnt.DTOs;
using crudesnt.Models;

namespace crudesnt.Controllers;

[ApiController]
[Route("api/v1/[controller]")] // Jalur endpoint: /api/v1/auth/...
public class AuthController : ControllerBase
{
    private readonly MicrosoftAuthOptions _authOptions; // Konfigurasi Microsoft Entra ID dari appsettings / User Secrets
    private readonly IWebHostEnvironment _environment;  // Mengecek apakah aplikasi berjalan di Development atau Production
    private readonly IAllowedUserService _allowedUserService; // Validasi daftar ketat maksimal 3 user Microsoft
    private readonly AppDbContext _context;             // Sinkronisasi profil user ke SQLite saat login
    private readonly ILogger<AuthController> _logger;   // Structured Logging audit autentikasi

    public AuthController(
        IOptions<MicrosoftAuthOptions> authOptions,
        IWebHostEnvironment environment,
        IAllowedUserService allowedUserService,
        AppDbContext context,
        ILogger<AuthController> logger)
    {
        _authOptions = authOptions.Value;
        _environment = environment;
        _allowedUserService = allowedUserService;
        _context = context;
        _logger = logger;
    }

    // GET /api/v1/auth/status — Info publik mode login (tanpa membocorkan siapa saja 3 email yang diizinkan!)
    [AllowAnonymous]
    [HttpGet("status")]
    public ActionResult<AuthStatusDto> GetStatus()
    {
        return Ok(new AuthStatusDto(
            AuthMode: "MicrosoftOnly",
            TenantMode: _authOptions.TenantId,
            MaxAllowedUsers: MicrosoftAuthOptions.MaxAllowedUsers,
            IsMicrosoftConfigured: _authOptions.IsConfigured(),
            AutoRedirectToMicrosoft: _authOptions.AutoRedirectToMicrosoft,
            UiLocales: _authOptions.UiLocales,
            IsDevMockLoginActive: _authOptions.CanUseDevMockLogin(_environment)));
    }

    // GET /api/v1/auth/microsoft-login?email=... — Pintu masuk aplikasi (redirect ke Microsoft OIDC asli, atau simulasi lokal khusus Development)
    [AllowAnonymous]
    [HttpGet("microsoft-login")]
    public async Task<IActionResult> MicrosoftLogin([FromQuery] string? email = null, CancellationToken ct = default)
    {
        // 1. JALUR PRODUKSI: Jika ClientId (GUID) & ClientSecret Azure sudah diisi -> selalu gunakan login resmi Microsoft!
        if (_authOptions.IsConfigured())
        {
            var properties = new AuthenticationProperties { RedirectUri = "/" };
            if (!string.IsNullOrWhiteSpace(email))
            {
                properties.Items["login_hint"] = email.Trim();
            }

            return Challenge(properties, OpenIdConnectDefaults.AuthenticationScheme);
        }

        // 2. JALUR SIMULASI LOKAL (HANYA aktif di Development ketika EnableDevMockLogin = true & Azure belum diisi)
        if (_authOptions.CanUseDevMockLogin(_environment))
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return Redirect("/?error=dev_email_required");
            }

            var normalizedEmail = email.Trim().ToLowerInvariant();

            // Tetap menegakkan aturan KETAT 3 USER yang sama persis dengan produksi!
            if (!_allowedUserService.IsAllowed(normalizedEmail))
            {
                _logger.LogWarning("[DEV SIMULASI] Login ditolak (bukan bagian dari 3 user terdaftar): {Email}", normalizedEmail);
                return Redirect("/?error=not_allowed");
            }

            var userId = $"dev-ms-oid-{normalizedEmail}";
            var namePart = normalizedEmail.Split('@')[0].Replace('.', ' ').Replace('_', ' ');
            var displayName = string.Join(' ', namePart
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(word => char.ToUpperInvariant(word[0]) + word[1..]));

            // Simpan/perbarui profil user di database SQLite (sama seperti alur OIDC OnTokenValidated)
            var existingUser = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
            if (existingUser is null)
            {
                _context.Users.Add(new User
                {
                    Id = userId,
                    Email = normalizedEmail,
                    FullName = displayName,
                    CreatedAt = DateTime.UtcNow,
                    LastLoginAt = DateTime.UtcNow
                });
            }
            else
            {
                existingUser.FullName = displayName;
                existingUser.LastLoginAt = DateTime.UtcNow;
            }
            await _context.SaveChangesAsync(ct);

            // Terbitkan HttpOnly Cookie sesi yang identik dengan sesi Microsoft Entra ID v2
            var claims = new[]
            {
                new Claim("oid", userId),
                new Claim("preferred_username", normalizedEmail),
                new Claim("name", displayName)
            };

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme, "name", "roles");
            var principal = new ClaimsPrincipal(identity);

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                new AuthenticationProperties { IsPersistent = true });

            _logger.LogInformation("[DEV SIMULASI] Login lokal berhasil untuk {Email}", normalizedEmail);
            return Redirect("/");
        }

        // 3. Jika Production dan Azure belum dikonfigurasi -> tolak dengan pesan aman
        return Redirect("/?error=azure_not_configured");
    }

    // GET /api/v1/auth/me — Mengambil profil user Microsoft yang sedang aktif (wajib login DAN masuk 3 user yang diizinkan)
    [Authorize(Policy = AllowedMicrosoftUserRequirement.PolicyName)]
    [HttpGet("me")]
    public ActionResult<AuthUserDto> GetCurrentUser()
    {
        var userId = MicrosoftClaimsHelper.GetUserId(User);
        var email = MicrosoftClaimsHelper.GetEmail(User);
        if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(email))
        {
            return Unauthorized();
        }

        var fullName = MicrosoftClaimsHelper.GetFullName(User);
        var provider = _authOptions.CanUseDevMockLogin(_environment) ? "Microsoft (Simulasi Lokal)" : "Microsoft";
        return Ok(new AuthUserDto(userId, fullName, email, "User", provider));
    }

    // POST /api/v1/auth/logout — Menghapus sesi HttpOnly Cookie lokal (wajib menyertakan header Anti-CSRF "X-CSRF: 1")
    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme); // Hapus Cookie sesi di browser
        return NoContent(); // HTTP 204 No Content
    }
}
