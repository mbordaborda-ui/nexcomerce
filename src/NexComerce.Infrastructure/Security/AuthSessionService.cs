using Microsoft.EntityFrameworkCore;
using NexComerce.Domain.Tenancy;
using NexComerce.Infrastructure.Persistence;

namespace NexComerce.Infrastructure.Security;

public sealed record RefreshResult(User User, Tenant Tenant, string RawToken, RefreshToken Token);

/// <summary>
/// Owns refresh-token rotation and session lifecycle. Raw tokens only live in the
/// HttpOnly cookie; the database stores a SHA-256 hash.
/// </summary>
public sealed class AuthSessionService(AppDbContext db, JwtOptions options)
{
    public async Task<(string RawToken, RefreshToken Token)> CreateAsync(User user, string? ip, string? userAgent,
        bool rememberMe, CancellationToken ct = default)
    {
        var raw = SecureToken.Create();
        var now = DateTime.UtcNow;
        var token = new RefreshToken
        {
            TenantId = user.TenantId,
            UserId = user.Id,
            SessionId = Guid.NewGuid(),
            TokenHash = SecureToken.Hash(raw),
            ExpiresAt = rememberMe ? now.AddDays(options.RefreshTokenDays) : now.AddHours(options.RefreshTokenHoursWithoutRemember),
            CreatedByIp = ip,
            UserAgent = Trim(userAgent),
            LastUsedAt = now,
            Persistent = rememberMe
        };
        db.RefreshTokens.Add(token);
        await db.SaveChangesAsync(ct);
        return (raw, token);
    }

    public async Task<RefreshResult?> RotateAsync(string rawToken, string? ip, string? userAgent,
        bool rememberMe, CancellationToken ct = default)
    {
        var hash = SecureToken.Hash(rawToken);
        var current = await db.RefreshTokens.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (current is null) return null;

        // Reuse of an already rotated token is a strong signal of theft: kill that session family.
        if (current.RevokedAt is not null)
        {
            if (current.ReplacedByTokenHash is not null)
                await RevokeSessionAsync(current.UserId, current.SessionId, "refresh_token_reuse", ct);
            return null;
        }
        if (current.ExpiresAt <= DateTime.UtcNow) return null;

        var user = await db.Users.IgnoreQueryFilters().Include(u => u.Tenant)
            .FirstOrDefaultAsync(u => u.Id == current.UserId, ct);
        if (user is null || !user.IsActive || user.Tenant is null || !user.Tenant.IsActive) return null;

        // Keep the session lifetime chosen at login. The rememberMe argument is ignored
        // on rotation so a non-persistent session cannot silently become persistent.
        var persistent = current.Persistent;
        var now = DateTime.UtcNow;
        var rawNext = SecureToken.Create();
        current.RevokedAt = now;
        current.RevokeReason = "rotated";
        current.ReplacedByTokenHash = SecureToken.Hash(rawNext);
        current.LastUsedAt = now;

        var next = new RefreshToken
        {
            TenantId = current.TenantId,
            UserId = current.UserId,
            SessionId = current.SessionId,
            TokenHash = current.ReplacedByTokenHash,
            ExpiresAt = persistent ? now.AddDays(options.RefreshTokenDays) : now.AddHours(options.RefreshTokenHoursWithoutRemember),
            CreatedByIp = ip,
            UserAgent = Trim(userAgent),
            LastUsedAt = now,
            Persistent = persistent
        };
        db.RefreshTokens.Add(next);
        await db.SaveChangesAsync(ct);

        return new RefreshResult(user, user.Tenant, rawNext, next);
    }

    public async Task<bool> RevokeAsync(string rawToken, string reason = "logout", CancellationToken ct = default)
    {
        var hash = SecureToken.Hash(rawToken);
        var token = await db.RefreshTokens.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.TokenHash == hash && t.RevokedAt == null, ct);
        if (token is null) return false;
        token.RevokedAt = DateTime.UtcNow;
        token.RevokeReason = reason;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task RevokeAllAsync(Guid userId, string reason, CancellationToken ct = default)
    {
        var tokens = await db.RefreshTokens.IgnoreQueryFilters()
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ToListAsync(ct);
        if (tokens.Count == 0) return;
        var now = DateTime.UtcNow;
        foreach (var token in tokens)
        {
            token.RevokedAt = now;
            token.RevokeReason = reason;
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<RefreshToken>> ActiveSessionsAsync(Guid userId, CancellationToken ct = default)
    {
        var tokens = await db.RefreshTokens.IgnoreQueryFilters().AsNoTracking()
            .Where(t => t.UserId == userId && t.RevokedAt == null && t.ExpiresAt > DateTime.UtcNow)
            .OrderByDescending(t => t.LastUsedAt)
            .ToListAsync(ct);

        // One row per session (the most recent rotation), not one row per rotation.
        return tokens
            .GroupBy(t => t.SessionId)
            .Select(g => g.OrderByDescending(t => t.LastUsedAt).First())
            .ToList();
    }

    public async Task<bool> RevokeSessionAsync(Guid userId, Guid sessionId, string reason = "session_revoked",
        CancellationToken ct = default)
    {
        var tokens = await db.RefreshTokens.IgnoreQueryFilters()
            .Where(t => t.UserId == userId && t.SessionId == sessionId && t.RevokedAt == null)
            .ToListAsync(ct);
        if (tokens.Count == 0) return false;
        var now = DateTime.UtcNow;
        foreach (var token in tokens)
        {
            token.RevokedAt = now;
            token.RevokeReason = reason;
        }
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<int> CleanupAsync(CancellationToken ct = default)
    {
        var cutoff = DateTime.UtcNow.AddDays(-60);
        var stale = await db.RefreshTokens.IgnoreQueryFilters()
            .Where(t => t.ExpiresAt < cutoff || (t.RevokedAt != null && t.RevokedAt < cutoff))
            .ToListAsync(ct);
        if (stale.Count == 0) return 0;
        db.RefreshTokens.RemoveRange(stale);
        await db.SaveChangesAsync(ct);
        return stale.Count;
    }

    private static string? Trim(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Length <= 400 ? value : value[..400];
}
