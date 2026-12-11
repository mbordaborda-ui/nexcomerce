using NexComerce.Domain.Common;

namespace NexComerce.Domain.Tenancy;

/// <summary>
/// Invitación enviada por correo para que un empleado cree su propia cuenta.
/// El token se guarda hasheado y nunca se persiste en texto plano.
/// </summary>
public class UserInvitation : TenantEntity
{
    public string Email { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.Cashier;
    public Guid? BranchId { get; set; }
    public string? Phone { get; set; }
    public string Permissions { get; set; } = string.Empty;
    public string TokenHash { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public DateTime? AcceptedAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public DateTime? LastSentAt { get; set; }
    public Guid InvitedByUserId { get; set; }
    public string InvitedByName { get; set; } = string.Empty;

    public Branch? Branch { get; set; }

    public string[] PermissionList() =>
        Permissions.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public bool IsPending => AcceptedAt is null && RevokedAt is null && ExpiresAt > DateTime.UtcNow;
}
