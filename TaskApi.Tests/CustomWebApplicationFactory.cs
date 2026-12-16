using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;           // Untuk mengonfigurasi environment pengujian ("Testing")
using Microsoft.AspNetCore.Mvc.Testing;       // Tech stack WebApplicationFactory<Program> untuk Integration Testing
using Microsoft.AspNetCore.TestHost;          // ConfigureTestServices: mengganti skema auth produksi menjadi tiruan saat test
using Microsoft.Data.Sqlite;                  // Koneksi SQLite in-memory agar test cepat & terisolasi
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using crudesnt.Data;

namespace crudesnt.Tests;

// CustomWebApplicationFactory menjalankan seluruh pipeline ASP.NET Core di memori dengan:
// 1. Database SQLite In-Memory (bersih, tidak mengotori tasks.db asli)
// 2. 3 akun Microsoft uji di AllowedUsers (user1@outlook.com, user2@contoso.com, user3@hotmail.com)
// 3. TestMicrosoftAuthHandler untuk mensimulasikan login Microsoft (sementara Policy 3 User & CSRF tetap 100% kode produksi!)
public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    public const string AllowedUser1Email = "user100@outlook.com";
    public const string AllowedUser2Email = "user200@contoso.com";
    public const string AllowedUser3Email = "user300@hotmail.com";
    public const string NonAllowedUser4Email = "orangluar@outlook.com";

    private SqliteConnection? _connection;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            // Suntikkan tepat 3 akun Microsoft yang diizinkan untuk seluruh skenario Integration Test
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["MicrosoftAuth:TenantId"] = "common",
                ["MicrosoftAuth:ClientId"] = "11111111-1111-1111-1111-111111111111",
                ["MicrosoftAuth:ClientSecret"] = "test-client-secret",
                ["MicrosoftAuth:UiLocales"] = "id-ID",
                ["MicrosoftAuth:AutoRedirectToMicrosoft"] = "true",
                ["MicrosoftAuth:AllowedUsers:0"] = AllowedUser1Email,
                ["MicrosoftAuth:AllowedUsers:1"] = AllowedUser2Email,
                ["MicrosoftAuth:AllowedUsers:2"] = AllowedUser3Email
            });
        });

        builder.ConfigureTestServices(services =>
        {
            // Ganti database file menjadi SQLite In-Memory
            var descriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
            if (descriptor is not null)
            {
                services.Remove(descriptor);
            }

            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();
            services.AddDbContext<AppDbContext>(options => options.UseSqlite(_connection));

            // Gunakan TestMicrosoftAuthHandler sebagai skema autentikasi default saat pengujian
            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = TestMicrosoftAuthHandler.SchemeName;
                options.DefaultChallengeScheme = TestMicrosoftAuthHandler.SchemeName;
                options.DefaultScheme = TestMicrosoftAuthHandler.SchemeName;
            })
            .AddScheme<AuthenticationSchemeOptions, TestMicrosoftAuthHandler>(
                TestMicrosoftAuthHandler.SchemeName, _ => { });
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);

        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Database.EnsureCreated(); // Buat tabel Users & Tasks di database in-memory

        return host;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _connection?.Dispose();
        }
    }
}
