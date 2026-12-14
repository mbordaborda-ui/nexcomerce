using NexComerce.Infrastructure.Security;

namespace NexComerce.Api.Middleware;

/// <summary>
/// Keeps the public demo session read-only: visitors can browse every section and use
/// the WhatsApp bot simulator, but any write outside the session endpoints is rejected.
/// </summary>
public sealed class DemoReadOnlyMiddleware(RequestDelegate next)
{
    private static readonly HashSet<string> WriteMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        HttpMethods.Post,
        HttpMethods.Put,
        HttpMethods.Patch,
        HttpMethods.Delete
    };

    private static readonly string[] AllowedPaths =
    [
        "/api/auth/refresh",
        "/api/auth/logout",
        "/api/auth/demo",
        "/api/whatsapp/simulate"
    ];

    public async Task InvokeAsync(HttpContext context)
    {
        var isDemo = context.User.Identity?.IsAuthenticated == true &&
                     context.User.FindFirst(DemoAccount.ClaimType)?.Value == "true";
        if (isDemo &&
            WriteMethods.Contains(context.Request.Method) &&
            context.Request.Path.StartsWithSegments("/api") &&
            !AllowedPaths.Any(path => context.Request.Path.StartsWithSegments(path)))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new
            {
                message = "Estás en la demo de solo lectura. Crea tu propia cuenta para guardar cambios.",
                code = "demo_read_only",
                status = StatusCodes.Status403Forbidden
            });
            return;
        }

        await next(context);
    }
}
