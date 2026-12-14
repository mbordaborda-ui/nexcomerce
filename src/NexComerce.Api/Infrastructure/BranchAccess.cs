using NexComerce.Domain.Common;

namespace NexComerce.Api.Infrastructure;

/// <summary>
/// Resolves and validates the branch a write operation targets. Owners and admins may pick
/// any branch; a user assigned to a store is pinned to it and cannot act on another one.
/// </summary>
public static class BranchAccess
{
    /// <summary>True when the current user must be confined to a single branch.</summary>
    public static bool IsScoped(this CurrentUser current) =>
        current.Role is not (UserRole.Owner or UserRole.Admin) && current.BranchId.HasValue;

    /// <summary>
    /// Returns the branch to use for a write. A scoped user always lands on their own store;
    /// requesting a different branch is forbidden. An unscoped user may pass any branch.
    /// </summary>
    public static Guid? Resolve(this CurrentUser current, Guid? requested)
    {
        if (!current.IsScoped()) return requested ?? current.BranchId;

        if (requested.HasValue && requested.Value != current.BranchId)
            Guard.Forbidden("Solo puedes operar en la sucursal que tienes asignada.");

        return current.BranchId;
    }

    /// <summary>Throws when a scoped user tries to touch a different branch's record.</summary>
    public static void EnsureOwn(this CurrentUser current, Guid? branchId)
    {
        if (current.IsScoped() && branchId != current.BranchId)
            Guard.Forbidden("No tienes acceso a datos de otra sucursal.");
    }
}
