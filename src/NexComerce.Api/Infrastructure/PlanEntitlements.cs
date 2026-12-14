using Microsoft.EntityFrameworkCore;
using NexComerce.Domain.Billing;
using NexComerce.Domain.Tenancy;
using NexComerce.Infrastructure.Persistence;

namespace NexComerce.Api.Infrastructure;

/// <summary>
/// Single place that decides whether a tenant may create another user, branch or product.
/// Endpoints must call this instead of comparing against hardcoded numbers.
/// </summary>
public static class PlanEntitlements
{
    public static PlanLimits LimitsFor(Tenant tenant) => PlanLimits.For(tenant.Plan);

    public static bool IsTrialExpired(Tenant tenant) =>
        tenant.TrialEndsAt.HasValue && tenant.TrialEndsAt.Value <= DateTime.UtcNow;

    public static async Task EnsureCanInviteUserAsync(AppDbContext db, Tenant tenant)
    {
        var limits = LimitsFor(tenant);
        var activeUsers = await db.Users.CountAsync();
        var pendingInvitations = await db.UserInvitations.CountAsync(i =>
            i.AcceptedAt == null && i.RevokedAt == null && i.ExpiresAt > DateTime.UtcNow);
        if (activeUsers + pendingInvitations >= limits.Users)
            throw LimitReached(limits, "usuarios", limits.Users);
    }

    public static async Task EnsureCanAddBranchAsync(AppDbContext db, Tenant tenant)
    {
        var limits = LimitsFor(tenant);
        if (await db.Branches.CountAsync() >= limits.Branches)
            throw LimitReached(limits, "sucursales", limits.Branches);
    }

    public static async Task EnsureCanAddProductAsync(AppDbContext db, Tenant tenant)
    {
        var limits = LimitsFor(tenant);
        if (await db.Products.CountAsync() >= limits.Products)
            throw LimitReached(limits, "productos", limits.Products);
    }

    private static ApiException LimitReached(PlanLimits limits, string resource, int max) =>
        new($"Tu plan {limits.Name} permite hasta {max:N0} {resource}. Actualiza tu plan para agregar más.",
            StatusCodes.Status403Forbidden, "plan_limit_reached");
}
