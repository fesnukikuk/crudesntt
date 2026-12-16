using System.Security.Claims;              // Membentuk ClaimsPrincipal tiruan sesuai format klaim Microsoft Entra ID v2
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;   // Base class AuthenticationHandler untuk simulasi login di Integration Test
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace crudesnt.Tests;

// Handler autentikasi tiruan khusus lingkungan "Testing" (agar 'dotnet test' bisa menguji policy 3 user tanpa internet ke Azure)
public sealed class TestMicrosoftAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "TestMicrosoft";
    public const string UserIdHeader = "X-Test-User-Id";
    public const string UserEmailHeader = "X-Test-User-Email";
    public const string UserNameHeader = "X-Test-User-Name";

    public TestMicrosoftAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder) : base(options, logger, encoder)
    {
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        // Jika request uji tidak membawa header email Microsoft -> dianggap belum login (401 Unauthorized)
        if (!Request.Headers.TryGetValue(UserEmailHeader, out var emailValues) ||
            string.IsNullOrWhiteSpace(emailValues.ToString()))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var email = emailValues.ToString().Trim();
        var userId = Request.Headers.TryGetValue(UserIdHeader, out var idValues) && !string.IsNullOrWhiteSpace(idValues.ToString())
            ? idValues.ToString().Trim()
            : $"ms-oid-{email}";
        var fullName = Request.Headers.TryGetValue(UserNameHeader, out var nameValues) && !string.IsNullOrWhiteSpace(nameValues.ToString())
            ? nameValues.ToString().Trim()
            : "Microsoft Test User";

        // Buat klaim identik dengan token asli Microsoft Entra ID v2.0 (oid, preferred_username, name)
        var claims = new[]
        {
            new Claim("oid", userId),
            new Claim("preferred_username", email),
            new Claim("name", fullName)
        };

        var identity = new ClaimsIdentity(claims, SchemeName);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, SchemeName);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
