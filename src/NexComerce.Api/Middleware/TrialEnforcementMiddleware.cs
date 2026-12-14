using Microsoft.EntityFrameworkCore;
using NexComerce.Api.Infrastructure;
using NexComerce.Infrastructure.Persistence;

namespace NexComerce.Api.Middleware;

/// <summary>
/// After the trial ends, reads stay available but writes are rejected with 402 so the
/// business can still review its data while it picks a plan.
/// Auth, billing and webhooks stay open: without them nobody could pay or recover access.
/// </summary>
public sealed class TrialEnforcementMiddleware(RequestDelegate next)
{
    private static readonly HashSet<string> WriteMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        HttpMethods.Post,
        HttpMethods.Put,
        HttpMethods.Patch,
        HttpMethods.Delete
    };

    private static readonly string[] AllowedPrefixes =
    [
        "/api/auth",
        "/api/billing",
        "/api/webhooks",
        "/api/platform"
    ];

    public async Task InvokeAsync(HttpContext context, AppDbContext db)
    {
        if (!ShouldCheck(context))
        {
            await next(context);
            return;
        }

        if (!Guid.TryParse(context.User.FindFirst("tenant_id")?.Value, out var tenantId))
        {
            await next(context);
            return;
        }

        var tenant = await db.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == tenantId);
        if (tenant is null || !PlanEntitlements.IsTrialExpired(tenant))
        {
            await next(context);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status402PaymentRequired;
        await context.Response.WriteAsJsonAsync(new
        {
            message = "Tu prueba gratuita terminó. Elige un plan para seguir registrando datos.",
            code = "trial_expired",
            status = StatusCodes.Status402PaymentRequired
        });
    }

    private static bool ShouldCheck(HttpContext context) =>
        context.User.Identity?.IsAuthenticated == true &&
        WriteMethods.Contains(context.Request.Method) &&
        context.Request.Path.StartsWithSegments("/api") &&
        !AllowedPrefixes.Any(prefix => context.Request.Path.StartsWithSegments(prefix));
}
