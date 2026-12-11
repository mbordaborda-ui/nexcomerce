using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Xunit;

namespace NexComerce.IntegrationTests;

public sealed class TenantIsolationTests
{
    [Fact]
    public async Task One_business_cannot_read_another_business_data()
    {
        using var factory = new NexComerceApiFactory();
        using var alpha = factory.CreateApiClient();
        using var beta = factory.CreateApiClient();

        var alphaAuth = await RegisterAsync(alpha, "owner@alpha-business.com", "Alpha Business");
        var betaAuth = await RegisterAsync(beta, "owner@beta-business.com", "Beta Business");

        alpha.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", alphaAuth.Token);
        beta.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", betaAuth.Token);

        var created = await alpha.PostAsJsonAsync("/api/products", new
        {
            name = "Producto exclusivo de Alpha",
            sku = "ALPHA-001",
            price = 120m,
            cost = 60m,
            isActive = true,
            trackStock = true,
            stock = 5,
            minStock = 0
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var product = await created.Content.ReadFromJsonAsync<ProductPayload>();
        Assert.NotNull(product);

        var alphaList = await alpha.GetFromJsonAsync<PagePayload<ProductPayload>>("/api/products?pageSize=100");
        Assert.Contains(alphaList!.Items, item => item.Id == product!.Id);

        var betaList = await beta.GetFromJsonAsync<PagePayload<ProductPayload>>("/api/products?pageSize=100");
        Assert.NotNull(betaList);
        Assert.DoesNotContain(betaList!.Items, item => item.Id == product!.Id);

        var direct = await beta.GetAsync($"/api/products/{product!.Id}");
        Assert.Equal(HttpStatusCode.NotFound, direct.StatusCode);

        var betaMe = await beta.GetFromJsonAsync<MePayload>("/api/auth/me");
        Assert.NotNull(betaMe);
        Assert.Equal("Beta Business", betaMe!.Tenant.Name);
    }

    [Fact]
    public async Task Anonymous_users_cannot_create_tenant_records()
    {
        using var factory = new NexComerceApiFactory();
        using var client = factory.CreateApiClient();

        var response = await client.PostAsJsonAsync("/api/products", new
        {
            name = "Sin dueño",
            sku = "NONE-001",
            price = 10m,
            cost = 1m
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Team_invitations_are_scoped_to_the_current_business()
    {
        using var factory = new NexComerceApiFactory();
        using var alpha = factory.CreateApiClient();
        using var beta = factory.CreateApiClient();

        var alphaAuth = await RegisterAsync(alpha, "team@alpha-business.com", "Alpha Team");
        var betaAuth = await RegisterAsync(beta, "team@beta-business.com", "Beta Team");

        alpha.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", alphaAuth.Token);
        beta.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", betaAuth.Token);

        var invited = await alpha.PostAsJsonAsync("/api/team/invitations", new
        {
            fullName = "Nueva Persona",
            email = "nueva@alpha-business.com",
            role = "Cashier",
            branchId = (Guid?)null,
            phone = (string?)null,
            permissions = Array.Empty<string>()
        });
        Assert.Equal(HttpStatusCode.Created, invited.StatusCode);

        var alphaInvites = await alpha.GetFromJsonAsync<List<InvitationPayload>>("/api/team/invitations");
        Assert.Contains(alphaInvites!, invitation => invitation.Email == "nueva@alpha-business.com");

        var betaInvites = await beta.GetFromJsonAsync<List<InvitationPayload>>("/api/team/invitations");
        Assert.DoesNotContain(betaInvites!, invitation => invitation.Email == "nueva@alpha-business.com");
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

    private sealed record AuthPayload(string Token, UserPayload User, TenantPayload Tenant);

    private sealed record MePayload(UserPayload User, TenantPayload Tenant);

    private sealed record UserPayload(Guid Id, string Email);

    private sealed record TenantPayload(Guid Id, string Name, string Slug);

    private sealed record ProductPayload(Guid Id, string Name, string Sku);

    private sealed record InvitationPayload(Guid Id, string Email, string Status);

    private sealed record PagePayload<T>(List<T> Items, int Total);
}
