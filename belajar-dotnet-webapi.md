# Cara Menjalankan Proyek `TaskApi` (.NET 8)

Panduan singkat untuk menginstal prasyarat, menjalankan tes otomatis, dan membuka website fullstack `TaskApi` di komputer lokal.

---

## 1. Prasyarat
Pastikan **.NET 8 SDK** sudah terpasang (cek dengan `dotnet --version`). Jika belum, instal lewat PowerShell:

```powershell
winget install Microsoft.DotNet.SDK.8
```

Tutup dan buka ulang PowerShell setelah instalasi selesai.

---

## 2. Menjalankan Tes & Aplikasi
Pastikan posisi terminal berada di folder root **`E:\learn-Net`**:

```powershell
# 1. Jalankan 12 automated tests
dotnet test

# 2. Jalankan website fullstack
dotnet run --project TaskApi

# (Opsional) Mode auto-reload saat mengedit file C#
dotnet watch run --project TaskApi
```

Setelah berjalan, buka di browser:
- **Aplikasi Web:** `http://localhost:5150`
- **Swagger UI:** `http://localhost:5150/swagger`
- **Health Check:** `http://localhost:5150/health`

---

## 3. Cara Login

### Opsi A — Simulasi Lokal (Default di `Development`, Tanpa Azure)
Langsung bisa dicoba di `http://localhost:5150` menggunakan 3 email yang terdaftar di `TaskApi/appsettings.json`:
- **Lolos login (3 user terdaftar):** `user1@outlook.com`, `user2@outlook.com`, atau `user3@outlook.com` → klik **Berikutnya** → masuk ke Dashboard.
- **Ditolak (user ke-4):** coba email lain (mis. `user4@outlook.com`) → otomatis ditolak.

### Opsi B — Login Akun Microsoft Asli (Azure Portal / Microsoft Entra ID)
1. Buka **https://entra.microsoft.com** (atau **https://portal.azure.com**) → **App registrations** → **+ New registration**.
2. Pilih **Supported account types:** *Accounts in any organizational directory and personal Microsoft accounts*.
3. Isi **Redirect URI (Web):** `http://localhost:5150/signin-oidc` → klik **Register**.
4. Salin **Application (client) ID** (format GUID) ke `"ClientId"` dan isi 3 email asli di `"AllowedUsers"` pada `TaskApi/appsettings.json`.
   - *(Opsional untuk menampilkan logo/branding perusahaan di layar pertama: isi `"TenantId"` dengan GUID Tenant organisasi atau isi `"DomainHint"`.)*
5. Buat secret di menu **Certificates & secrets** → **+ New client secret** → salin **Value**, lalu simpan lewat PowerShell di `E:\learn-Net`:
   ```powershell
   dotnet user-secrets init --project TaskApi
   dotnet user-secrets set "MicrosoftAuth:ClientSecret" "TEMPEL_SECRET_VALUE_DI_SINI" --project TaskApi
   ```
6. Restart server (`Ctrl+C`, lalu `dotnet run --project TaskApi`) dan buka `http://localhost:5150`.

---

## 4. Menjalankan dengan Docker (Opsional)
Dari folder `E:\learn-Net\TaskApi`:

```powershell
docker build -t taskapi .
docker run -p 8080:8080 -e MicrosoftAuth__ClientId="GUID_AZURE" -e MicrosoftAuth__ClientSecret="SECRET_AZURE" taskapi
```

---

## 5. Troubleshooting Singkat
- **`MSB1009: Project file does not exist`** → Pastikan Anda berada di folder root `E:\learn-Net` saat menjalankan `dotnet run --project TaskApi` (atau jalankan `dotnet run` saja jika sudah berada di dalam folder `TaskApi`).
- **`MSB3021` / `CS2012` (`TaskApi.exe` / `TaskApi.dll` terkunci)** → Hentikan server yang masih berjalan (`Ctrl+C`) sebelum menjalankan `dotnet test` atau `dotnet build`.
- **Error skema database SQLite setelah mengubah `Models/`** → Hentikan server, hapus `TaskApi\tasks.db`, lalu jalankan ulang `dotnet run --project TaskApi`.
