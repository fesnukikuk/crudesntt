using System.Security.Claims; // Library standar .NET untuk membaca informasi identitas (Claims) pengguna

namespace crudesnt.Auth;

// Helper pembaca klaim standar Microsoft Entra ID v2.0 (endpoint /common/v2.0)
// Diperlukan karena akun Microsoft pribadi & kantor kadang menaruh email/ID di nama claim berbeda
public static class MicrosoftClaimsHelper
{
    private const string ObjectIdClaimType = "http://schemas.microsoft.com/identity/claims/objectidentifier";

    // Mengambil ID unik permanen milik akun Microsoft (prioritas: oid -> NameIdentifier -> sub)
    public static string? GetUserId(ClaimsPrincipal? principal)
    {
        if (principal is null) return null;

        return principal.FindFirstValue("oid")
            ?? principal.FindFirstValue(ObjectIdClaimType)
            ?? principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? principal.FindFirstValue("sub");
    }

    // Mengambil email login Microsoft (preferred_username adalah standar utama Entra ID v2 untuk akun pribadi & kantor)
    public static string? GetEmail(ClaimsPrincipal? principal)
    {
        if (principal is null) return null;

        var raw = principal.FindFirstValue("preferred_username")
               ?? principal.FindFirstValue(ClaimTypes.Email)
               ?? principal.FindFirstValue("email")
               ?? principal.FindFirstValue(ClaimTypes.Upn);

        return string.IsNullOrWhiteSpace(raw) ? null : raw.Trim().ToLowerInvariant();
    }

    // Mengambil nama tampilan pengguna dari profil Microsoft
    public static string GetFullName(ClaimsPrincipal? principal)
    {
        if (principal is null) return "Microsoft User";

        return principal.FindFirstValue("name")
            ?? principal.FindFirstValue(ClaimTypes.Name)
            ?? GetEmail(principal)
            ?? "Microsoft User";
    }
}
