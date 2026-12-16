using Microsoft.AspNetCore.Authorization; // Tech stack Policy-Based Authorization bawaan ASP.NET Core

namespace crudesnt.Auth;

// Persyaratan otorisasi khusus: user harus sudah login Microsoft DAN masuk dalam 3 akun AllowedUsers
public sealed class AllowedMicrosoftUserRequirement : IAuthorizationRequirement
{
    public const string PolicyName = "AllowedMicrosoftUsersOnly"; // Nama policy yang dipakai di [Authorize(Policy = ...)]
}

// AuthorizationHandler ini dijalankan pada SETIAP request API (Defense in Depth)
// Jadi jika salah satu dari 3 user dicabut dari daftar AllowedUsers, sesi cookie lamanya langsung tertolak 403!
public sealed class AllowedMicrosoftUserHandler : AuthorizationHandler<AllowedMicrosoftUserRequirement>
{
    private readonly IAllowedUserService _allowedUserService; // Layanan cek daftar 3 akun Microsoft
    private readonly ILogger<AllowedMicrosoftUserHandler> _logger; // Structured Logging audit keamanan

    public AllowedMicrosoftUserHandler(
        IAllowedUserService allowedUserService,
        ILogger<AllowedMicrosoftUserHandler> logger)
    {
        _allowedUserService = allowedUserService;
        _logger = logger;
    }

    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        AllowedMicrosoftUserRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true)
        {
            return Task.CompletedTask; // Belum login -> biarkan middleware Authentication membalas 401 Unauthorized
        }

        var email = MicrosoftClaimsHelper.GetEmail(context.User);
        if (_allowedUserService.IsAllowed(email))
        {
            context.Succeed(requirement); // Lolos! Akun Microsoft termasuk dalam 3 user yang diizinkan
        }
        else
        {
            // Log peringatan keamanan tanpa membocorkan daftar email yang diizinkan ke penyerang
            _logger.LogWarning("Akses API ditolak (403 Forbidden) untuk akun Microsoft non-allowlist: {Email}", email ?? "(kosong)");
        }

        return Task.CompletedTask; // Jika Succeed tidak dipanggil -> ASP.NET Core otomatis balas 403 Forbidden
    }
}
