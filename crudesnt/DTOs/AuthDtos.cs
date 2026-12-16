namespace crudesnt.DTOs; // Namespace khusus DTO (kontrak JSON antara Frontend dan Backend)

// DTO informasi profil akun Microsoft yang sedang login (dikembalikan oleh GET /api/v1/auth/me)
public record AuthUserDto(
    string UserId,    // Microsoft Object ID (oid/sub)
    string FullName,  // Nama lengkap dari akun Microsoft
    string Email,     // Email akun Microsoft yang lolos daftar 3 user
    string Role,      // Peran aplikasi lokal
    string Provider); // Selalu "Microsoft"

// DTO status konfigurasi autentikasi publik (TIDAK membocorkan daftar 3 email rahasia ke pengguna anonim!)
public record AuthStatusDto(
    string AuthMode,               // "MicrosoftOnly"
    string TenantMode,             // "common" atau GUID Tenant perusahaan
    int MaxAllowedUsers,           // Batas maksimal user (3)
    bool IsMicrosoftConfigured,    // true jika ClientId (GUID valid) & ClientSecret Azure sudah diisi
    bool AutoRedirectToMicrosoft,  // true jika browser otomatis diarahkan ke halaman login Microsoft
    string UiLocales,              // Bahasa UI halaman login Microsoft ("id-ID")
    bool IsDevMockLoginActive);    // true HANYA di Development saat simulasi login lokal aktif
