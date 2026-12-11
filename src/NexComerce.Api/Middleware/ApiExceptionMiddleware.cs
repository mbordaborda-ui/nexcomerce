using System.Text.Json;
using NexComerce.Api.Infrastructure;

namespace NexComerce.Api.Middleware;

public sealed class ApiExceptionMiddleware(RequestDelegate next, ILogger<ApiExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (ApiException ex)
        {
            await WriteAsync(context, ex.StatusCode, ex.Message, ex.Code);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected error on {Path}", context.Request.Path);
            await WriteAsync(context, 500, "Ocurrió un error inesperado. Intenta nuevamente.", "server_error");
        }
    }

    private static async Task WriteAsync(HttpContext context, int status, string message, string? code)
    {
        if (context.Response.HasStarted) return;
        context.Response.Clear();
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsync(JsonSerializer.Serialize(new { message, code, status }, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        }));
    }
}

public sealed class SecurityHeadersMiddleware(RequestDelegate next, IHostEnvironment environment)
{
    public Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";
        headers["Cross-Origin-Opener-Policy"] = "same-origin";

        if (!environment.IsDevelopment())
        {
            headers["Content-Security-Policy"] =
                "default-src 'self'; img-src 'self' data: blob: https:; " +
                "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; " +
                "script-src 'self' 'unsafe-inline'; connect-src 'self' https:; " +
                "font-src 'self' data: https://fonts.gstatic.com; frame-ancestors 'none'; " +
                "base-uri 'self'; form-action 'self'";
        }

        return next(context);
    }
}
