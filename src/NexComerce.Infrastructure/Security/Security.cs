using Microsoft.IdentityModel.Tokens;
using NexComerce.Domain.Common;
using NexComerce.Domain.Tenancy;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace NexComerce.Infrastructure.Security;

public class JwtOptions
{
    public string Key { get; set; } = "nexcomerce-super-secret-development-key-change-me-2026";
    public string Issuer { get; set; } = "NexComerce";
    public string Audience { get; set; } = "NexComerceApp";
    /// <summary>Access token lifetime. Keep it short; the refresh cookie renews the session.</summary>
    public int ExpirationMinutes { get; set; } = 30;
    /// <summary>Refresh token/session lifetime when the user chooses "recordarme".</summary>
    public int RefreshTokenDays { get; set; } = 30;
    public int RefreshTokenHoursWithoutRemember { get; set; } = 12;
}

public static class SecureToken
{
    public static string Create(int bytes = 32)
    {
        var buffer = RandomNumberGenerator.GetBytes(bytes);
        return Convert.ToBase64String(buffer).Replace('+', '-').Replace('/', '_').TrimEnd('=');
    }

    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

    public static bool FixedTimeEquals(string? left, string? right)
    {
        if (string.IsNullOrEmpty(left) || string.IsNullOrEmpty(right)) return false;
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(left), Encoding.UTF8.GetBytes(right));
    }
}

public static class PasswordHasher
{
    // OWASP 2023+ recommendation for PBKDF2-HMAC-SHA256.
    private const int Iterations = 600_000;
    private const int SaltSize = 16;
    private const int KeySize = 32;

    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeySize);
        return $"v1.{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(key)}";
    }

    public static bool Verify(string password, string stored)
    {
        try
        {
            var parts = stored.Split('.');
            if (parts.Length != 4 || parts[0] != "v1") return false;
            var iterations = int.Parse(parts[1]);
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>True when an existing hash should be upgraded after a successful login.</summary>
    public static bool NeedsRehash(string stored)
    {
        var parts = stored.Split('.');
        return parts.Length != 4 || parts[0] != "v1" ||
               !int.TryParse(parts[1], out var iterations) || iterations < Iterations;
    }
}

/// <summary>Identity used by the public read-only demo session.</summary>
public static class DemoAccount
{
    public const string TenantSlug = "empire-store";
    public const string Email = "visitante.demo@nexcomerce.app";
    public const string ClaimType = "demo";

    public static bool IsDemo(User user) =>
        string.Equals(user.Email, Email, StringComparison.OrdinalIgnoreCase);
}

public sealed class JwtTokenService(JwtOptions options)
{
    public (string Token, DateTime ExpiresAt) Create(User user, Tenant tenant)
    {
        var expires = DateTime.UtcNow.AddMinutes(options.ExpirationMinutes);
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role.ToString()),
            new("tenant_id", user.TenantId.ToString()),
            new("tenant_name", tenant.Name),
            new("tenant_slug", tenant.Slug),
            new("branch_id", user.BranchId?.ToString() ?? string.Empty),
            new("permissions", string.Join(',', user.PermissionList())),
            new("security_stamp", user.SecurityStamp),
            new("email_verified", (user.EmailVerifiedAt is not null).ToString().ToLowerInvariant())
        };
        if (DemoAccount.IsDemo(user)) claims.Add(new Claim(DemoAccount.ClaimType, "true"));

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Key)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: options.Issuer,
            audience: options.Audience,
            claims: claims,
            expires: expires,
            signingCredentials: credentials);

        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}

public static class SlugHelper
{
    public static string Create(string value)
    {
        var normalized = value.Trim().ToLowerInvariant()
            .Replace("á", "a").Replace("é", "e").Replace("í", "i").Replace("ó", "o").Replace("ú", "u")
            .Replace("ñ", "n").Replace("ü", "u");
        var chars = normalized.Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray();
        var slug = new string(chars);
        while (slug.Contains("--")) slug = slug.Replace("--", "-");
        return slug.Trim('-');
    }
}
