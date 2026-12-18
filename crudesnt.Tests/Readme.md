Langkah 1: Daftarkan aplikasi di Microsoft Entra
Buka https://entra.microsoft.com (atau https://portal.azure.com), lalu pilih App registrations → New registration.
Pilih tipe akun yang mendukung akun organisasi dan personal Microsoft. Di Authentication, tambahkan platform Web dan Redirect URI yang sesuai dengan profil yang digunakan:
http://localhost:5150/signin-oidc
https://localhost:7150/signin-oidc
Klik Register dan salin Application (client) ID berbentuk GUID.

Langkah 2: Konfigurasikan ClientId dan daftar akun
Jangan simpan kredensial di appsettings.json. Dari root repository (E:\crush), jalankan:
```powershell
dotnet user-secrets set "MicrosoftAuth:ClientId" "<APPLICATION_CLIENT_ID_GUID>" --project .\crudesnt\crudesnt.csproj
dotnet user-secrets set "MicrosoftAuth:AllowedUsers:0" "<email-microsoft-1>" --project .\crudesnt\crudesnt.csproj
dotnet user-secrets set "MicrosoftAuth:AllowedUsers:1" "<email-microsoft-2>" --project .\crudesnt\crudesnt.csproj
dotnet user-secrets set "MicrosoftAuth:AllowedUsers:2" "<email-microsoft-3>" --project .\crudesnt\crudesnt.csproj
```
Ganti nilai email dengan akun Microsoft yang diizinkan. Maksimal tiga akun. `TenantId` tetap `common` untuk menerima akun organisasi dan personal Microsoft.
Langkah 3: Buat dan simpan ClientSecret
Di Entra, buka Certificates & secrets → New client secret. Salin Value (bukan Secret ID), lalu simpan sebagai user secret:
```powershell
dotnet user-secrets set "MicrosoftAuth:ClientSecret" "<CLIENT_SECRET_VALUE>" --project .\crudesnt\crudesnt.csproj
```

Langkah 4: Restart server dan login
Di terminal server, tekan Ctrl+C, lalu jalankan ulang:
```powershell
dotnet run --project .\crudesnt\crudesnt.csproj
```
Buka http://localhost:5150:
Browser otomatis menuju halaman login resmi Microsoft (login.microsoftonline.com) dalam Bahasa Indonesia.
Jika login dengan salah satu dari 3 email di AllowedUsers → Anda langsung masuk ke dashboard crudesnt.
Jika login dengan akun Microsoft ke-4 (tidak ada di daftar) → otomatis ditolak dan kembali ke halaman awal dengan pesan Akses ditolak.


Mode simulasi login tidak aktif secara default. Login Microsoft yang sesungguhnya membutuhkan Application (client) ID dan ClientSecret yang valid, serta Redirect URI yang persis cocok dengan URL aplikasi. Bila dibutuhkan untuk pengembangan lokal saja, simulasi dapat diaktifkan secara eksplisit dengan `MicrosoftAuth:EnableDevMockLogin=true`; simulasi tidak memverifikasi identitas Microsoft dan tidak boleh digunakan sebagai login produksi.