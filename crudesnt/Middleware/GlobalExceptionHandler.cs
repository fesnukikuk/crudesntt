using Microsoft.AspNetCore.Diagnostics; // Tech stack IExceptionHandler bawaan .NET 8+ untuk penanganan error terpusat
using Microsoft.AspNetCore.Mvc;         // Berisi class ProblemDetails sesuai standar internasional RFC 9457

namespace crudesnt.Middleware; // Namespace khusus komponen pipeline HTTP & penanganan error

// GlobalExceptionHandler menangkap seluruh exception tak terduga agar Controller tetap bersih tanpa blok try-catch berulang
public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger; // Tech stack Structured Logging bawaan ASP.NET Core

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) // Disuntikkan otomatis oleh DI Container
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // Petakan jenis exception ke HTTP Status Code dan judul ramah pengguna
        var (statusCode, title) = exception switch
        {
            KeyNotFoundException => (StatusCodes.Status404NotFound, "Resource tidak ditemukan"),
            UnauthorizedAccessException => (StatusCodes.Status403Forbidden, "Anda tidak memiliki izin akses"),
            InvalidOperationException => (StatusCodes.Status409Conflict, "Terjadi konflik status data"),
            _ => (StatusCodes.Status500InternalServerError, "Terjadi kesalahan internal pada server")
        };

        // Structured Logging: gunakan {Placeholder} (BUKAN string interpolation $"...") agar mudah dicari di Grafana/Seq/Datadog
        _logger.LogError(
            exception,
            "Request gagal pada {Method} {Path} dengan status {StatusCode}. TraceId: {TraceId}",
            httpContext.Request.Method,
            httpContext.Request.Path,
            statusCode,
            httpContext.TraceIdentifier);

        // RFC 9457 ProblemDetails: format JSON seragam yang aman (stack trace TIDAK bocor ke pengguna di Production)
        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = statusCode == StatusCodes.Status500InternalServerError
                ? "Silakan coba lagi atau kirimkan traceId ke tim support."
                : exception.Message,
            Instance = httpContext.Request.Path
        }; 
        problem.Extensions["traceId"] = httpContext.TraceIdentifier; // ID unik untuk mencocokkan keluhan user dengan log server

        httpContext.Response.StatusCode = statusCode; // Set status HTTP respons
        await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken); // Kirim JSON ProblemDetails ke frontend
        return true; // Return true menandakan exception sudah selesai ditangani
    }
}
