namespace NexComerce.Infrastructure.Tenancy;

/// <summary>
/// Ambient branch for the current request. Set only when the signed-in user must be
/// restricted to one store; owners and admins leave it empty and see every branch.
/// </summary>
public interface IBranchContext
{
    Guid? BranchId { get; }
    bool IsScoped { get; }
    void SetBranch(Guid branchId);
    void Clear();
}

public sealed class BranchContext : IBranchContext
{
    public Guid? BranchId { get; private set; }
    public bool IsScoped => BranchId.HasValue;

    public void SetBranch(Guid branchId) => BranchId = branchId;
    public void Clear() => BranchId = null;
}
