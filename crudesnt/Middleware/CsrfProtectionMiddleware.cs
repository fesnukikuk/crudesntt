using Microsoft.AspNetCore.Mvc; // Berisi ProblemDetails (RFC 9457) untuk respons error 403 yang rapi

namespace crudesnt.Middleware;

// Proteksi Anti-CSRF (Cross-Site Request Forgery) khusus arsitektur Cookie BFF (Backend-for-Frontend)
// Prinsip keamanan: browser otomatis melampirkan Cookie pada request lintas situs, namun TIDAK bisa menyisipkan
// custom header "X-CSRF: 1" dari situs jahat tanpa izin CORS preflight dari server kita!
public sealed class CsrfProtectionMiddleware
{
    public const string HeaderName = "X-CSRF"; // Nama header anti-CSRF yang wajib dikirim oleh frontend
    public const string ExpectedValue = "1";   // Nilai header yang diharapkan

    private static readonly HashSet<string> MutatingMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        HttpMethods.Post,
        HttpMethods.Put,
        HttpMethods.Patch,
        HttpMethods.Delete
    };

    private readonly RequestDelegate _next;

    public CsrfProtectionMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // Hanya periksa endpoint /api/... yang mengubah data (POST, PUT, PATCH, DELETE)
        var isApiPath = context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase);
        var isMutating = MutatingMethods.Contains(context.Request.Method);

        if (isApiPath && isMutating)
        {
            var headerValue = context.Request.Headers[HeaderName].ToString();
            if (!string.Equals(headerValue, ExpectedValue, StringComparison.Ordinal))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = "Validasi Anti-CSRF gagal",
                    Detail = $"Request {context.Request.Method} ke API wajib menyertakan header '{HeaderName}: {ExpectedValue}'.",
                    Instance = context.Request.Path
                });
                return;
            }
        }

        await _next(context); // Lolos pemeriksaan CSRF -> lanjutkan ke middleware berikutnya
    }
}
