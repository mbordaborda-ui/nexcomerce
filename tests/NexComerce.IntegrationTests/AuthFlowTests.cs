using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NexComerce.Domain.Common;
using NexComerce.Domain.Tenancy;
using NexComerce.Infrastructure.Persistence;
using NexComerce.Infrastructure.Security;
using Xunit;

namespace NexComerce.IntegrationTests;

public sealed class AuthFlowTests
{
    [Fact]
    public async Task Register_login_and_me_round_trip()
    {
        using var factory = new NexComerceApiFactory();
        using var client = factory.CreateApiClient();

        var auth = await RegisterAsync(client, "owner@alpha.com", "Alpha Store");
        Assert.False(string.IsNullOrWhiteSpace(auth.Token));
        Assert.Equal("owner@alpha.com", auth.User.Email);
        Assert.Equal("Alpha Store", auth.Tenant.Name);
        Assert.True(auth.User.Permissions.Count > 0);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        var me = await client.GetFromJsonAsync<MePayload>("/api/auth/me");
        Assert.NotNull(me);
        Assert.Equal(auth.User.Id, me!.User.Id);
        Assert.Equal("Alpha Store", me.Tenant.Name);
    }

    [Fact]
    public async Task Protected_endpoint_requires_authentication()
    {
        using var factory = new NexComerceApiFactory();
        using var client = factory.CreateApiClient();

        var response = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_is_rejected_and_account_locks_after_repeated_failures()
    {
        using var factory = new NexComerceApiFactory();
        using var client = factory.CreateApiClient();
        await RegisterAsync(client, "lock@alpha.com", "Lock Store");

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var response = await client.PostAsJsonAsync("/api/auth/login", new
            {
                email = "lock@alpha.com",
                password = "not-the-right-password"
            });
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        var locked = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email = "lock@alpha.com",
            password = "not-the-right-password"
        });
        Assert.Equal(HttpStatusCode.TooManyRequests, locked.StatusCode);
    }

    [Fact]
    public async Task Password_can_be_reset_with_a_single_use_token()
    {
        using var factory = new NexComerceApiFactory();
        using var client = factory.CreateApiClient();
        var auth = await RegisterAsync(client, "reset@alpha.com", "Reset Store");

        // Simulate the emailed link by writing a known token hash straight into the store.
        const string rawToken = "known-reset-token-for-tests";
        using (var scope = factory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Id == auth.User.Id);
            user.PasswordResetTokenHash = SecureToken.Hash(rawToken);
            user.PasswordResetExpiresAt = DateTime.UtcNow.AddMinutes(30);
            await db.SaveChangesAsync();
        }

        using var anonymous = factory.CreateApiClient();
        var reset = await anonymous.PostAsJsonAsync("/api/auth/reset-password", new
        {
            token = rawToken,
            newPassword = "BrandNewPass123!"
        });
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);

        var reused = await anonymous.PostAsJsonAsync("/api/auth/reset-password", new
        {
            token = rawToken,
            newPassword = "AnotherPass123!"
        });
        Assert.Equal(HttpStatusCode.BadRequest, reused.StatusCode);

        var login = await anonymous.PostAsJsonAsync("/api/auth/login", new
        {
            email = "reset@alpha.com",
            password = "BrandNewPass123!"
        });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task Invitation_preview_and_accept_creates_scoped_user()
    {
        using var factory = new NexComerceApiFactory();
        using var ownerClient = factory.CreateApiClient();
        var owner = await RegisterAsync(ownerClient, "owner@invite.com", "Invite Store");

        const string rawToken = "known-invitation-token-for-tests";
        using (var scope = factory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.UserInvitations.Add(new UserInvitation
            {
                TenantId = owner.Tenant.Id,
                Email = "employee@invite.com",
                FullName = "Empleado Ejemplo",
                Role = UserRole.Cashier,
                Permissions = string.Join(',', Permissions.DefaultFor(UserRole.Cashier)),
                TokenHash = SecureToken.Hash(rawToken),
                ExpiresAt = DateTime.UtcNow.AddDays(7),
                InvitedByUserId = owner.User.Id,
                InvitedByName = owner.User.FullName
            });
            await db.SaveChangesAsync();
        }

        using var guest = factory.CreateApiClient();
        var preview = await guest.GetFromJsonAsync<InvitationPreviewPayload>(
            $"/api/auth/invitations/preview?token={rawToken}");
        Assert.NotNull(preview);
        Assert.Equal("Invite Store", preview!.BusinessName);
        Assert.Equal("employee@invite.com", preview.Email);

        var accepted = await guest.PostAsJsonAsync("/api/auth/invitations/accept", new
        {
            token = rawToken,
            fullName = "Empleado Ejemplo",
            password = "EmployeePass123!"
        });
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        var payload = await accepted.Content.ReadFromJsonAsync<AuthPayload>();
        Assert.NotNull(payload);
        Assert.Equal("employee@invite.com", payload!.User.Email);
        Assert.True(payload.User.EmailVerified);

        // The token is single use.
        var reused = await guest.PostAsJsonAsync("/api/auth/invitations/accept", new
        {
            token = rawToken,
            fullName = "Empleado Ejemplo",
            password = "EmployeePass123!"
        });
        Assert.Equal(HttpStatusCode.Conflict, reused.StatusCode);

        using var loginClient = factory.CreateApiClient();
        var login = await loginClient.PostAsJsonAsync("/api/auth/login", new
        {
            email = "employee@invite.com",
            password = "EmployeePass123!"
        });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task Refresh_rejects_calls_without_csrf_protection()
    {
        using var factory = new NexComerceApiFactory();
        using var client = factory.CreateApiClient();
        await RegisterAsync(client, "csrf@alpha.com", "CSRF Store");

        var response = await client.PostAsync("/api/auth/refresh", content: null);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static async Task<AuthPayload> RegisterAsync(HttpClient client, string email, string businessName)
    {
        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            businessName,
            fullName = "Owner Test",
            email,
            password = "OwnerPass123!",
            phone = "+57 300 000 0000",
            businessType = "Retail",
            country = "Colombia",
            currency = "COP",
            currencySymbol = "$"
        });
        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<AuthPayload>();
        Assert.NotNull(payload);
        return payload!;
    }

    private sealed record AuthPayload(string Token, DateTime ExpiresAt, UserPayload User, TenantPayload Tenant,
        BranchPayload? Branch, List<string> Permissions, bool EmailVerified);

    private sealed record MePayload(UserPayload User, TenantPayload Tenant, BranchPayload? Branch,
        List<string> Permissions);

    private sealed record UserPayload(Guid Id, string FullName, string Email, string Role, List<string> Permissions,
        bool EmailVerified);

    private sealed record TenantPayload(Guid Id, string Name, string Slug, string Plan);

    private sealed record BranchPayload(Guid Id, string Name);

    private sealed record InvitationPreviewPayload(Guid Id, string BusinessName, string Email, string FullName,
        string Role);
}
