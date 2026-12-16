# === STAGE 1: BUILD (Hanya untuk kompilasi kode C# menjadi binary DLL) ===
# Image SDK berisi compiler .NET (ukuran besar, tidak dipakai di produksi)
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
    
# Salin daftar paket NuGet dulu agar fitur layer cache Docker efisien
COPY ["crudesnt.csproj", "./"]
RUN dotnet restore "crudesnt.csproj"

# Salin seluruh sisa kode sumber dan kompilasi dalam mode Release teroptimasi
COPY . .
RUN dotnet publish "crudesnt.csproj" -c Release -o /app/publish /p:UseAppHost=false

# === STAGE 2: RUNTIME (Image akhir yang ringan & aman untuk server produksi) ===
# Hanya memuat runtime ASP.NET Core (jauh lebih kecil & aman tanpa compiler)
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
 
# Port HTTP default kontainer non-root di .NET 8+
EXPOSE 8080

# Ambil HANYA hasil kompilasi dari Stage 1 (kode sumber mentah dibuang)
COPY --from=build /app/publish .

# Keamanan standar industri: jalankan aplikasi sebagai non-root user
USER $APP_UID

# Perintah utama untuk menjalankan server web Kestrel
ENTRYPOINT ["dotnet", "crudesnt.dll"]
