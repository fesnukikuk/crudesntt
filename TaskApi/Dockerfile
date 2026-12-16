# === STAGE 1: BUILD (Hanya untuk kompilasi kode C# menjadi binary DLL) ===
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build   # Image SDK berisi compiler .NET (besar, tidak boleh dipakai di produksi)
WORKDIR /src                                     # Menetapkan folder kerja di dalam kontainer build

COPY ["crudesnt.csproj", "./"]                    # Salin daftar paket NuGet dulu agar fitur layer cache Docker efisien
RUN dotnet restore "crudesnt.csproj"              # Unduh seluruh library (EF Core, JWT, Swagger, dll.)

COPY . .                                         # Salin seluruh sisa kode sumber aplikasi
RUN dotnet publish "crudesnt.csproj" -c Release -o /app/publish /p:UseAppHost=false # Kompilasi mode Release teroptimasi

# === STAGE 2: RUNTIME (Image akhir yang ringan & aman untuk server produksi) ===
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final # Hanya memuat runtime ASP.NET Core (jauh lebih kecil & aman tanpa compiler)
WORKDIR /app                                      # Folder kerja aplikasi saat berjalan
EXPOSE 8080                                       # Port HTTP default kontainer non-root di .NET 8+

COPY --from=build /app/publish .                  # Ambil HANYA hasil kompilasi dari Stage 1 (kode sumber mentah dibuang)
USER $APP_UID                                     # Keamanan standar industri: jalankan aplikasi sebagai non-root user

ENTRYPOINT ["dotnet", "crudesnt.dll"]              # Perintah utama untuk menjalankan server web Kestrel
