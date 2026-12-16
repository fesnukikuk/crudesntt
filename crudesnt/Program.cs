using System.Threading.RateLimiting;                       // Algoritma pembatasan trafik (FixedWindowRateLimiter)
using Microsoft.AspNetCore.Authentication.Cookies;         // Tech stack Cookie BFF (HttpOnly, anti-XSS)
using Microsoft.AspNetCore.Authentication.OpenIdConnect;   // Tech stack OpenID Connect resmi untuk Login Microsoft
using Microsoft.AspNetCore.Authorization;                  // Tech stack Policy-Based Authorization
using Microsoft.AspNetCore.Mvc;                            // Format respons error RFC 9457 (ProblemDetails)
using Microsoft.AspNetCore.RateLimiting;                   // Middleware Rate Limiting bawaan .NET 7/8+
using Microsoft.EntityFrameworkCore;                       // Tech stack ORM Entity Framework Core (SQLite)
using Microsoft.IdentityModel.Protocols.OpenIdConnect;     // Standar OAuth2/OIDC Authorization Code + PKCE
using Microsoft.IdentityModel.Tokens;                      // Validasi Issuer & tanda tangan token Microsoft Entra ID
using Microsoft.OpenApi.Models;                            // Konfigurasi Swagger/OpenAPI UI
using crudesnt.Auth;
using crudesnt.Data;
using crudesnt.Middleware;
using crudesnt.Models;

var builder = WebApplication.CreateBuilder(args); // Titik masuk aplikasi .NET: memuat appsettings, User Secrets, & Env Variables

// =========================================================================
// 1. REGISTRASI SERVICES KE DEPENDENCY INJECTION (DI) CONTAINER
// =========================================================================

builder.Services.AddControllers();          // Mengaktifkan arsitektur Controller ASP.NET Core Web API
builder.Services.AddEndpointsApiExplorer(); // Membantu Swagger membaca metadata seluruh endpoint

// Tech stack OpenAPI/Swagger: dokumentasi interaktif endpoint di /swagger
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "crudesnt — Microsoft-Only Auth (Max 3 Users)",
        Version = "v1",
        Description = "ASP.NET Core Web API Fullstack dengan Microsoft OpenID Connect (Tenant common), Cookie BFF, Allowlist 3 User, EF Core, & Anti-CSRF."
    });
});

// Tech stack Error Handling standar industri: format JSON RFC 9457 ProblemDetails + IExceptionHandler (.NET 8+)
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// Tech stack Database ORM (EF Core + SQLite): otomatis ber-lifetime 'Scoped' (1 instance per HTTP request)
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));

// Konfigurasi Microsoft Auth + layanan Allowlist 3 User (Options Pattern + Dependency Injection)
builder.Services.Configure<MicrosoftAuthOptions>(
    builder.Configuration.GetSection(MicrosoftAuthOptions.SectionName));
builder.Services.AddSingleton<IAllowedUserService, AllowedUserService>();
builder.Services.AddSingleton<IAuthorizationHandler, AllowedMicrosoftUserHandler>();

// Tech stack CORS: izinkan frontend di port lain (mis. React/Vite) + AllowCredentials agar Cookie BFF ikut terkirim
builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
        policy.WithOrigins("http://localhost:5173", "http://localhost:3000", "http://localhost:5150")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials()); // Wajib saat frontend terpisah mengirim HttpOnly Cookie (fetch credentials: "include")
});

// =========================================================================
// 2. AUTENTIKASI KHUSUS AKUN MICROSOFT (OIDC Tenant "common" + Cookie BFF)
// =========================================================================
var msAuth = builder.Configuration.GetSection(MicrosoftAuthOptions.SectionName).Get<MicrosoftAuthOptions>()
    ?? new MicrosoftAuthOptions();

builder.Services.AddAuthentication(options =>
{
    // Cookie menyimpan sesi login secara aman (HttpOnly) setelah Microsoft memverifikasi identitas user
    options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    // Pakai Cookie sebagai DefaultChallengeScheme agar request /api/* yang belum login masuk ke OnRedirectToLogin -> balas JSON 401!
    // (Redirect ke halaman login Microsoft dipicu secara eksplisit oleh endpoint GET /api/v1/auth/microsoft-login)
    options.DefaultChallengeScheme = CookieAuthenticationDefaults.AuthenticationScheme;
})
.AddCookie(options =>
{
    options.Cookie.Name = "crudesnt.MicrosoftAuth";
    options.Cookie.HttpOnly = true;                        // Keamanan Anti-XSS: JavaScript browser TIDAK bisa mencuri cookie ini
    options.Cookie.SameSite = SameSiteMode.Lax;            // Diperlukan agar redirect balik dari login.microsoftonline.com berjalan mulus
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest; // Otomatis Secure pada HTTPS, tetap jalan di http://localhost dev
    options.ExpireTimeSpan = TimeSpan.FromHours(8);        // Sesi berakhir setelah 8 jam
    options.SlidingExpiration = true;                      // Perpanjang sesi otomatis selama user aktif

    // Untuk request ke /api/..., balas JSON 401/403 (BUKAN redirect HTML 302!) agar mudah ditangani oleh fetch() frontend
    options.Events = new CookieAuthenticationEvents
    {
        OnRedirectToLogin = async ctx =>
        {
            if (ctx.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase))
            {
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await ctx.Response.WriteAsJsonAsync(new ProblemDetails
                {
                    Status = StatusCodes.Status401Unauthorized,
                    Title = "Belum login",
                    Detail = "Silakan login menggunakan akun Microsoft terlebih dahulu.",
                    Instance = ctx.Request.Path
                });
                return;
            }
            ctx.Response.Redirect(ctx.RedirectUri);
        },
        OnRedirectToAccessDenied = async ctx =>
        {
            if (ctx.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase))
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                await ctx.Response.WriteAsJsonAsync(new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = "Akses ditolak",
                    Detail = "Akun Microsoft Anda tidak termasuk dalam 3 user yang diizinkan mengakses aplikasi ini.",
                    Instance = ctx.Request.Path
                });
                return;
            }
            ctx.Response.Redirect("/?error=not_allowed");
        }
    };
})
.AddOpenIdConnect(OpenIdConnectDefaults.AuthenticationScheme, options =>
{
    // Endpoint Microsoft Identity Platform v2.0 (TenantId = "common" mendukung akun pribadi & kantor/kampus)
    options.Authority = $"https://login.microsoftonline.com/{msAuth.TenantId}/v2.0";
    options.ClientId = msAuth.ClientId;
    options.ClientSecret = msAuth.ClientSecret;
    options.ResponseType = OpenIdConnectResponseType.Code; // Standar industri OAuth2/OIDC Authorization Code + PKCE
    options.CallbackPath = msAuth.CallbackPath;
    options.SignedOutCallbackPath = msAuth.SignedOutCallbackPath;
    options.SaveTokens = false;      // Tidak menyimpan raw token di cookie agar ukuran cookie kecil & lebih aman
    options.MapInboundClaims = false; // Pertahankan nama klaim asli Microsoft ("oid", "preferred_username", "email", "name")

    options.Scope.Clear();
    options.Scope.Add("openid");  // Wajib untuk OpenID Connect
    options.Scope.Add("profile"); // Mengambil nama lengkap user Microsoft
    options.Scope.Add("email");   // Mengambil alamat email akun Microsoft

    options.TokenValidationParameters = new TokenValidationParameters
    {
        NameClaimType = "name",
        RoleClaimType = "roles",
        ValidateIssuer = true,
        // Validasi Issuer khusus Tenant "common": Microsoft mengisi claim "iss" dengan GUID tenant asli milik user
        // (akun pribadi MSA memakai GUID 9188040d-6c67-4c5b-b112-36a304b66dad; akun kantor memakai GUID organisasinya)
        IssuerValidator = (issuer, _, _) =>
        {
            if (!msAuth.TenantId.Equals("common", StringComparison.OrdinalIgnoreCase) &&
                !msAuth.TenantId.Equals("consumers", StringComparison.OrdinalIgnoreCase) &&
                !msAuth.TenantId.Equals("organizations", StringComparison.OrdinalIgnoreCase))
            {
                var expected = $"https://login.microsoftonline.com/{msAuth.TenantId}/v2.0";
                if (issuer.Equals(expected, StringComparison.OrdinalIgnoreCase)) return issuer;
                throw new SecurityTokenInvalidIssuerException($"Issuer tidak sesuai tenant aplikasi: {issuer}");
            }

            if (Uri.TryCreate(issuer, UriKind.Absolute, out var uri) &&
                uri.Scheme == Uri.UriSchemeHttps &&
                uri.Host.Equals("login.microsoftonline.com", StringComparison.OrdinalIgnoreCase))
            {
                var segments = uri.AbsolutePath.Trim('/').Split('/');
                if (segments.Length == 2 &&
                    Guid.TryParse(segments[0], out _) &&
                    segments[1].Equals("v2.0", StringComparison.OrdinalIgnoreCase))
                {
                    return issuer;
                }
            }

            throw new SecurityTokenInvalidIssuerException($"Issuer Microsoft tidak valid: {issuer}");
        }
    };

    // Event ini mengatur parameter bahasa/branding saat redirect ke Microsoft & memverifikasi 3 user setelah login
    options.Events = new OpenIdConnectEvents
    {
        OnRedirectToIdentityProvider = ctx =>
        {
            // Paksa halaman login resmi Microsoft tampil dalam Bahasa Indonesia ("Masuk", "Berikutnya", "Opsi masuk")
            if (!string.IsNullOrWhiteSpace(msAuth.UiLocales))
            {
                ctx.ProtocolMessage.UiLocales = msAuth.UiLocales;
            }

            // Opsional: teruskan domain_hint agar Company Branding perusahaan langsung muncul meski TenantId = "common"
            if (!string.IsNullOrWhiteSpace(msAuth.DomainHint))
            {
                ctx.ProtocolMessage.DomainHint = msAuth.DomainHint;
            }

            // Opsional: teruskan email yang diketik user di layar awal sebagai OIDC login_hint ke Microsoft
            if (ctx.Properties.Items.TryGetValue("login_hint", out var loginHint) &&
                !string.IsNullOrWhiteSpace(loginHint))
            {
                ctx.ProtocolMessage.LoginHint = loginHint;
            }

            return Task.CompletedTask;
        },
        OnTokenValidated = async ctx =>
        {
            var allowedUserService = ctx.HttpContext.RequestServices.GetRequiredService<IAllowedUserService>();
            var logger = ctx.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("MicrosoftAuth");

            var email = MicrosoftClaimsHelper.GetEmail(ctx.Principal);
            var userId = MicrosoftClaimsHelper.GetUserId(ctx.Principal);

            // GERBANG KEAMANAN 1: Tolak segera jika akun Microsoft BUKAN salah satu dari 3 user di AllowedUsers!
            if (string.IsNullOrEmpty(userId) || !allowedUserService.IsAllowed(email))
            {
                logger.LogWarning("Login Microsoft ditolak (bukan bagian dari 3 user terdaftar): {Email}", email ?? "(kosong)");
                ctx.HandleResponse(); // Batalkan penerbitan Cookie sesi!
                ctx.Response.Redirect("/?error=not_allowed");
                return;
            }

            // Sinkronisasi/Simpan profil akun Microsoft yang lolos ke tabel Users (tanpa password)
            var db = ctx.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            var fullName = MicrosoftClaimsHelper.GetFullName(ctx.Principal);

            var existingUser = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ctx.HttpContext.RequestAborted);
            if (existingUser is null)
            {
                db.Users.Add(new User
                {
                    Id = userId,
                    Email = email!,
                    FullName = fullName,
                    CreatedAt = DateTime.UtcNow,
                    LastLoginAt = DateTime.UtcNow
                });
            }
            else
            {
                existingUser.Email = email!;
                existingUser.FullName = fullName;
                existingUser.LastLoginAt = DateTime.UtcNow;
            }

            await db.SaveChangesAsync(ctx.HttpContext.RequestAborted);
            logger.LogInformation("Login Microsoft berhasil untuk {Email} (UserId: {UserId})", email, userId);
        },
        OnRemoteFailure = ctx =>
        {
            // Tangani bila user membatalkan login di halaman Microsoft atau konfigurasi Azure bermasalah
            var logger = ctx.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("MicrosoftAuth");
            logger.LogWarning(ctx.Failure, "Proses login Microsoft gagal atau dibatalkan pengguna.");
            ctx.HandleResponse();
            ctx.Response.Redirect("/?error=microsoft_login_failed");
            return Task.CompletedTask;
        }
    };
});

// GERBANG KEAMANAN 2 (Defense in Depth): Policy Authorization yang mengecek daftar 3 user di SETIAP request API
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(AllowedMicrosoftUserRequirement.PolicyName, policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.AddRequirements(new AllowedMicrosoftUserRequirement());
    });
});

// Tech stack Rate Limiting bawaan .NET: melindungi API dari spam & brute-force (maks 60 req/menit per IP)
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("per-ip-fixed", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "local-client",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 60,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

// Tech stack Health Checks: endpoint monitoring GET /health untuk Kubernetes / Load Balancer
builder.Services.AddHealthChecks();

// =========================================================================
// 3. KONFIGURASI HTTP REQUEST MIDDLEWARE PIPELINE (Urutan Sangat Penting!)
// =========================================================================
var app = builder.Build();

// Fail-fast saat startup: langsung validasi bahwa AllowedUsers berisi 1..3 akun Microsoft
_ = app.Services.GetRequiredService<IAllowedUserService>();

// Khusus tahap belajar (Development): otomatis buat file SQLite & tabel bila belum ada
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();

    app.UseSwagger();   // Spesifikasi OpenAPI JSON
    app.UseSwaggerUI(); // Antarmuka dokumentasi di /swagger
}

app.UseExceptionHandler(); // Tangkap seluruh error tak terduga melalui GlobalExceptionHandler

if (!app.Environment.IsEnvironment("Testing"))
{
    app.UseHttpsRedirection();
}

app.UseDefaultFiles(); // Akses root "/" otomatis menyajikan wwwroot/index.html
app.UseStaticFiles();  // Menyajikan file frontend statis dari folder wwwroot

app.UseCors("FrontendPolicy");                  // 1. Izin CORS
app.UseRateLimiter();                           // 2. Pembatas trafik per IP
app.UseMiddleware<CsrfProtectionMiddleware>();  // 3. Proteksi Anti-CSRF untuk Cookie BFF pada POST/PUT/DELETE /api/*
app.UseAuthentication();                        // 4. Verifikasi sesi Cookie / OIDC Microsoft
app.UseAuthorization();                         // 5. Cek Policy AllowedMicrosoftUsersOnly (3 user saja!)

app.MapHealthChecks("/health"); // Endpoint monitoring GET /health -> "Healthy"
app.MapControllers().RequireRateLimiting("per-ip-fixed"); // Petakan semua Controller + Rate Limit

app.Run(); // Nyalakan web server Kestrel

// Membuka akses class Program bagi proyek Integration Test (crudesnt.Tests)
public partial class Program { }
