Langkah 1: Daftarkan Aplikasi di Microsoft Entra / Azure Portal
Buka https://entra.microsoft.com (atau https://portal.azure.com) lalu masuk dengan akun Microsoft Anda.
Masuk ke menu Identity → Applications → App registrations → klik + New registration.
Isi formulir berikut:
Name: TaskApi
Supported account types: pilih "Accounts in any organizational directory (Any Microsoft Entra ID tenant - Multitenant) and personal Microsoft accounts (e.g. Skype, Xbox)".
Redirect URI: pilih platform Web, lalu ketik:
text
http://localhost:5150/signin-oidc
Klik Register.
Langkah 2: Salin ClientId & Tentukan 3 Email di appsettings.json
Di halaman Overview aplikasi yang baru dibuat, salin Application (client) ID (format GUID, contoh: a1b2c3d4-e5f6-7890-abcd-ef1234567890).
Buka appsettings.json, ganti "ClientId" (yang saat ini masih "2413030062") dengan GUID tersebut, lalu isi 3 email Microsoft asli yang boleh masuk:
json
"MicrosoftAuth": {
  "TenantId": "common",
  "ClientId": "TEMPEL_APPLICATION_CLIENT_ID_GUID_DI_SINI",
  "ClientSecret": "",
  "CallbackPath": "/signin-oidc",
  "SignedOutCallbackPath": "/signout-callback-oidc",
  "UiLocales": "id-ID",
  "DomainHint": "",
  "AutoRedirectToMicrosoft": true,
  "AllowedUsers": [
    "email1@outlook.com",
    "email2@outlook.com",
    "email3@outlook.com"
  ]
}
Langkah 3: Buat & Simpan ClientSecret
Di Azure Portal, buka menu Certificates & secrets → klik + New client secret → klik Add.
Salin isi kolom Value (bukan Secret ID).
Jalankan perintah ini di PowerShell dari folder E:\learn-Net:
powershell
dotnet user-secrets init --project TaskApi
dotnet user-secrets set "MicrosoftAuth:ClientSecret" "TEMPEL_SECRET_VALUE_DI_SINI" --project TaskApi
Langkah 4: Restart Server & Login
Di terminal server, tekan Ctrl+C, lalu jalankan ulang:
powershell
dotnet run --project TaskApi
Buka http://localhost:5150:
Browser otomatis menuju halaman login resmi Microsoft (login.microsoftonline.com) dalam Bahasa Indonesia.
Jika login dengan salah satu dari 3 email di AllowedUsers → Anda langsung masuk ke Dashboard TaskApi.
Jika login dengan akun Microsoft ke-4 (tidak ada di daftar) → otomatis ditolak dan kembali ke halaman awal dengan pesan Akses ditolak.





Mode Simulasi Login Lokal (khusus Development) agar Anda bisa langsung mengetes seluruh alur login 3 user, penolakan user ke-4, Dashboard CRUD, dan Anti-BOLA di http://localhost:5150 tanpa harus mendaftar Azure Portal dulu. Mode ini otomatis nonaktif di Production dan otomatis beralih ke Microsoft OIDC asli begitu ClientId (GUID) & ClientSecret Azure diisi.

Mode simulasi login lokal khusus Development sudah ditambahkan; sedang memverifikasi build & dotnet test sekarang.

Mode Simulasi Login Lokal (khusus Development) sudah aktif dan seluruh 12/12 tes lulus!

Cara Langsung Mencoba Login di http://localhost:5150
Di terminal Anda, tekan Ctrl+C untuk menghentikan server lama, lalu jalankan ulang dari E:\learn-Net:
powershell
dotnet run --project TaskApi
(Jika nanti muncul error skema tabel Users karena bekas versi password lama, cukup hapus TaskApi\tasks.db lalu jalankan ulang perintah di atas.)
Buka http://localhost:5150 (Ctrl+F5), lalu uji skenario berikut:
Coba masuk sebagai salah satu dari 3 user terdaftar (lihat daftar di appsettings.json):
Ketik user1@outlook.com → klik Berikutnya → langsung masuk ke Dashboard TaskApi (coba tambah/edit/hapus tugas!).
Coba uji penolakan User ke-4:
Klik Keluar, lalu ketik email lain (mis. user4@outlook.com atau orangluar@gmail.com) → klik Berikutnya → langsung ditolak dengan pesan Akses ditolak (khusus 3 user).
Coba uji isolasi data antar 3 user (Anti-BOLA):
Masuk lagi sebagai user2@outlook.com → daftar tugas akan bersih terpisah dari milik user1@outlook.com.
Catatan Keamanan Produksi

Mode simulasi ini dikunci di MicrosoftAuthOptions.cs dan appsettings.Development.json sehingga:

Otomatis mati di Production, dan
Otomatis beralih ke halaman login resmi Microsoft (login.microsoftonline.com) begitu Anda nanti mengisi ClientId (GUID Azure) dan ClientSecret.