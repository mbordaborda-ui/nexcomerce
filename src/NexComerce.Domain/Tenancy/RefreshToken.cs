using NexComerce.Domain.Common;

namespace NexComerce.Domain.Tenancy;

/// <summary>
/// Refresh token rotativo asociado a una sesión (dispositivo/navegador).
/// El token se guarda hasheado; el valor en claro solo vive en la cookie HttpOnly.
/// </summary>
public class RefreshToken : TenantEntity
{
    public Guid UserId { get; set; }
    public Guid SessionId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public string? ReplacedByTokenHash { get; set; }
    public string? CreatedByIp { get; set; }
    public string? UserAgent { get; set; }
    public DateTime LastUsedAt { get; set; } = DateTime.UtcNow;
    public string? RevokeReason { get; set; }
    public bool Persistent { get; set; }

    public User? User { get; set; }

    public bool IsActive => RevokedAt is null && ExpiresAt > DateTime.UtcNow;
}
