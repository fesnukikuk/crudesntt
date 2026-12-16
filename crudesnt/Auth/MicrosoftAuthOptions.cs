namespace crudesnt.Auth; // Namespace khusus komponen Autentikasi & Otorisasi Microsoft

// Strongly-Typed Options Pattern: memetakan blok "MicrosoftAuth" di appsettings.json / User Secrets / Env Variables
public sealed class MicrosoftAuthOptions
{
    public const string SectionName = "MicrosoftAuth"; // Nama section di appsettings.json
    public const int MaxAllowedUsers = 3;              // Batas keras (hard limit): maksimal HANYA 3 akun Microsoft yang punya akses

    public string TenantId { get; set; } = "common"; // "common" = akun pribadi & kantor; isi GUID Tenant perusahaan agar Company Branding langsung tampil di layar pertama!
    public string ClientId { get; set; } = string.Empty; // Application (client) ID berbentuk GUID dari Microsoft Entra ID (Azure Portal)
    public string ClientSecret { get; set; } = string.Empty; // Rahasia aplikasi — WAJIB simpan via User Secrets / Env Variable!
    public string CallbackPath { get; set; } = "/signin-oidc"; // URL callback yang didaftarkan di Azure Portal (Redirect URI)
    public string SignedOutCallbackPath { get; set; } = "/signout-callback-oidc"; // URL callback setelah logout Microsoft
    public string UiLocales { get; set; } = "id-ID"; // Meminta halaman login resmi Microsoft tampil dalam Bahasa Indonesia ("Masuk", "Berikutnya")
    public string? DomainHint { get; set; } // Opsional: isi domain perusahaan (mis. "perusahaan.com") agar Company Branding langsung muncul meski TenantId = "common"
    public bool AutoRedirectToMicrosoft { get; set; } = true; // true = langsung arahkan ke halaman login Microsoft (seperti SharePoint) saat ClientId & ClientSecret sudah valid
    public bool EnableDevMockLogin { get; set; } = false; // HANYA untuk simulasi lokal di appsettings.Development.json (otomatis mati di Production & saat Azure sudah diisi)

    // Daftar email akun Microsoft yang diizinkan masuk (maksimal 3 user)
    public List<string> AllowedUsers { get; set; } = new();

    // Validasi bahwa ClientId benar-benar GUID Azure Entra ID yang valid dan ClientSecret sudah diisi
    public bool IsConfigured() =>
        Guid.TryParse(ClientId, out _) &&
        !string.IsNullOrWhiteSpace(ClientSecret);

    // Simulasi lokal HANYA boleh aktif di environment Development ketika kredensial Azure belum diisi
    public bool CanUseDevMockLogin(IHostEnvironment environment) =>
        environment.IsDevelopment() && EnableDevMockLogin && !IsConfigured();
}
