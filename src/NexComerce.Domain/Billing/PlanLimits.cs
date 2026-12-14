using NexComerce.Domain.Common;

namespace NexComerce.Domain.Billing;

/// <summary>
/// Single source of truth for what each plan allows.
/// Prices live in the API catalog; limits live here so every endpoint agrees.
/// </summary>
public sealed record PlanLimits(string Name, int Users, int Branches, int Products)
{
    public static readonly PlanLimits Starter = new("Starter", 5, 2, 500);
    public static readonly PlanLimits Growth = new("Growth", 15, 5, 5_000);
    public static readonly PlanLimits Business = new("Business", 100, 25, 100_000);

    public static PlanLimits For(Plan plan) => plan switch
    {
        Plan.Growth => Growth,
        Plan.Business => Business,
        _ => Starter
    };
}
