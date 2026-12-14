using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NexComerce.Domain.Billing;
using NexComerce.Domain.Catalog;
using NexComerce.Infrastructure.Persistence;
using Xunit;

namespace NexComerce.IntegrationTests;

public sealed class PlanEntitlementTests
{
    [Fact]
    public async Task Starter_branch_limit_returns_a_plan_error()
    {
        using var factory = new NexComerceApiFactory();
        using var client = factory.CreateApiClient();
        var auth = await RegisterAsync(client, "owner@branch-limit.com", "Sedes Limitadas");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);

        var second = await CreateBranchAsync(client, "Sede Norte", "NORTH");
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);

        var third = await CreateBranchAsync(client, "Sede Sur", "SOUTH");
        Assert.Equal(HttpStatusCode.Forbidden, third.StatusCode);

        var error = await third.Content.ReadFromJsonAsync<ErrorPayload>();
        Assert.NotNull(error);
        Assert.Equal("plan_limit_reached", error!.Code);
        Assert.Contains("2 sucursales", error.Message);
    }

    [Fact]
    public async Task Starter_user_limit_counts_active_users_and_pending_invitations()
    {
        using var factory = new NexComerceApiFactory();
        using var client = factory.CreateApiClient();
        var auth = await RegisterAsync(client, "owner@user-limit.com", "Equipo Limitado");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);

        // The owner already occupies one of the five Starter seats.
        for (var i = 1; i <= 4; i++)
        {
            var invited = await InviteAsync(client, $"persona{i}@user-limit.com");
            Assert.Equal(HttpStatusCode.Created, invited.StatusCode);
        }

        var blocked = await InviteAsync(client, "persona5@user-limit.com");
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);

        var error = await blocked.Content.ReadFromJsonAsync<ErrorPayload>();
        Assert.Equal("plan_limit_reached", error!.Code);
        Assert.Contains("5 usuarios", error.Message);
    }

    [Fact]
    public async Task Starter_product_limit_blocks_new_products_but_keeps_reads_working()
    {
        using var factory = new NexComerceApiFactory();
        using var client = factory.CreateApiClient();
        var auth = await RegisterAsync(client, "owner@product-limit.com", "Catalogo Limitado");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);

        await SeedProductsAsync(factory, auth.Tenant.Id, PlanLimits.Starter.Products);

        var blocked = await CreateProductAsync(client, "Producto extra", "EXTRA-001");
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);

        var error = await blocked.Content.ReadFromJsonAsync<ErrorPayload>();
        Assert.Equal("plan_limit_reached", error!.Code);

        var list = await client.GetAsync("/api/products?pageSize=1");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
    }

    [Fact]
    public async Task Expired_trial_blocks_writes_until_a_plan_is_activated()
    {
        using var factory = new NexComerceApiFactory();
        using var client = factory.CreateApiClient();
        var auth = await RegisterAsync(client, "owner@trial-expired.com", "Prueba Vencida");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);

        await ExpireTrialAsync(factory, auth.Tenant.Id);

        var blocked = await CreateProductAsync(client, "No deberia entrar", "TRIAL-001");
        Assert.Equal(HttpStatusCode.PaymentRequired, blocked.StatusCode);

        var error = await blocked.Content.ReadFromJsonAsync<ErrorPayload>();
        Assert.Equal("trial_expired", error!.Code);

        // Reads stay available so the business can review its data.
        var list = await client.GetAsync("/api/products?pageSize=1");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);

        // Billing stays available: choosing a plan clears the trial and unlocks writes.
        var checkout = await client.PostAsJsonAsync("/api/billing/checkout", new { plan = "Starter", cycle = "Monthly" });
        Assert.Equal(HttpStatusCode.OK, checkout.StatusCode);

        var afterCheckout = await CreateProductAsync(client, "Producto despues del pago", "PAID-001");
        Assert.Equal(HttpStatusCode.Created, afterCheckout.StatusCode);
    }

    private static async Task<HttpResponseMessage> CreateBranchAsync(HttpClient client, string name, string code) =>
        await client.PostAsJsonAsync("/api/team/branches", new
        {
            name,
            code,
            address = "Calle 1 # 2-3",
            city = "Bogota",
            phone = "+57 300 000 0000",
            isActive = true
        });

    private static async Task<HttpResponseMessage> CreateProductAsync(HttpClient client, string name, string sku) =>
        await client.PostAsJsonAsync("/api/products", new
        {
            name,
            sku,
            price = 10m,
            cost = 5m,
            isActive = true,
            trackStock = true,
            stock = 1,
            minStock = 0
        });

    private static async Task<HttpResponseMessage> InviteAsync(HttpClient client, string email) =>
        await client.PostAsJsonAsync("/api/team/invitations", new
        {
            fullName = "Invitado de prueba",
            email,
            role = "Cashier",
            branchId = (Guid?)null,
            phone = (string?)null,
            permissions = Array.Empty<string>()
        });

    private static async Task SeedProductsAsync(NexComerceApiFactory factory, Guid tenantId, int count)
    {
        using var scope = factory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.TenantBypass = true;
        db.Products.AddRange(Enumerable.Range(1, count).Select(i => new Product
        {
            TenantId = tenantId,
            Name = $"Producto semilla {i}",
            Sku = $"SEED-{i:00000}",
            Price = 1m,
            Cost = 0m
        }));
        await db.SaveChangesAsync();
    }

    private static async Task ExpireTrialAsync(NexComerceApiFactory factory, Guid tenantId)
    {
        using var scope = factory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var tenant = await db.Tenants.FirstAsync(t => t.Id == tenantId);
        tenant.TrialEndsAt = DateTime.UtcNow.AddMinutes(-1);
        await db.SaveChangesAsync();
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

    private sealed record AuthPayload(string Token, TenantPayload Tenant);

    private sealed record TenantPayload(Guid Id, string Name);

    private sealed record ErrorPayload(string Message, string Code);
}
