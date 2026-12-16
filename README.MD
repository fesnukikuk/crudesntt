# Cara Menjalankan 

## 
Pastikan posisi terminal berada di folder root

```powershell
# 1. Jalankan 12 automated tests
dotnet test

# 2. Jalankan website fullstack
dotnet run --project TaskApi

# (Opsional) Mode auto-reload saat mengedit file C#
dotnet watch run --project TaskApi
dotnet build
```

Setelah berjalan, buka di browser:
- **Aplikasi Web:** `http://localhost:5150`
---