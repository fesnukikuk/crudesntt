using Microsoft.Extensions.Options; // Tech stack Options Pattern bawaan .NET untuk membaca konfigurasi strongly-typed

namespace crudesnt.Auth;
  
// Interface layanan Allowlist 3 User (Dependency Inversion agar mudah dipakai di OIDC Event, Policy, & Unit Test)
public interface IAllowedUserService
{
    bool IsAllowed(string? email); // Cek apakah email Microsoft termasuk dalam 3 akun yang diizinkan
    int AllowedUserCount { get; }  // Jumlah akun Microsoft yang terdaftar (1..3)
}

// Implementasi penegakan aturan ketat: HANYA maksimal 3 akun Microsoft yang boleh mengakses aplikasi
public sealed class AllowedUserService : IAllowedUserService
{
    private readonly HashSet<string> _allowedEmails; // HashSet untuk pencarian super cepat O(1) dan case-insensitive

    public AllowedUserService(IOptions<MicrosoftAuthOptions> options)
    {
        var rawUsers = options.Value.AllowedUsers ?? new List<string>();

        var normalized = rawUsers
            .Where(email => !string.IsNullOrWhiteSpace(email))
            .Select(email => email.Trim().ToLowerInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Fail-Fast Validation: tolak sejak startup jika daftar kosong atau melebihi target 3 user!
        if (normalized.Count == 0)
        {
            throw new InvalidOperationException(
                "Konfigurasi 'MicrosoftAuth:AllowedUsers' tidak boleh kosong. Daftarkan 1 hingga 3 email akun Microsoft.");
        }

        if (normalized.Count > MicrosoftAuthOptions.MaxAllowedUsers)
        {
            throw new InvalidOperationException(
                $"Konfigurasi 'MicrosoftAuth:AllowedUsers' berisi {normalized.Count} akun, melebihi batas maksimal {MicrosoftAuthOptions.MaxAllowedUsers} user.");
        }

        _allowedEmails = new HashSet<string>(normalized, StringComparer.OrdinalIgnoreCase);
    }

    public int AllowedUserCount => _allowedEmails.Count;

    public bool IsAllowed(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return false;
        return _allowedEmails.Contains(email.Trim());
    }
}
