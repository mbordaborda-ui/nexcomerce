using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NexComerce.Domain.Billing;
using NexComerce.Domain.Common;
using NexComerce.Domain.Tenancy;
using NexComerce.Infrastructure.Persistence;
using NexComerce.Infrastructure.Security;
using Xunit;

namespace NexComerce.IntegrationTests;

public sealed class DemoModeTests
{
    [Fact]
    public async Task Demo_login_is_public_read_only_and_reuses_the_visitor_user()
    {
        using var factory = new NexComerceApiFactory();
        using var client = factory.CreateApiClient();

        // Without the demo tenant the endpoint reports the demo as unavailable.
        var unavailable = await client.PostAsync("/api/auth/demo", null);
        Assert.Equal(HttpStatusCode.NotFound, unavailable.StatusCode);

        var tenantId = await SeedDemoTenantAsync(factory);

        var login = await client.PostAsync("/api/auth/demo", null);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var payload = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        Assert.True(payload.RootElement.GetProperty("demo").GetBoolean());
        Assert.Equal("Empire Store", payload.RootElement.GetProperty("tenant").GetProperty("name").GetString());
        var token = payload.RootElement.GetProperty("token").GetString();
        Assert.False(string.IsNullOrWhiteSpace(token));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Reads work and /me keeps the demo flag (needed after a page reload).
        var me = await client.GetFromJsonAsync<JsonElement>("/api/auth/me");
        Assert.True(me.GetProperty("demo").GetBoolean());
        var products = await client.GetAsync("/api/products?pageSize=5");
        Assert.Equal(HttpStatusCode.OK, products.StatusCode);

        // The simulator is a safe POST used to try the bot.
        var simulate = await client.PostAsJsonAsync("/api/whatsapp/simulate", new { message = "Hola" });
        Assert.Equal(HttpStatusCode.OK, simulate.StatusCode);

        // Every write is blocked with a clear code.
        var create = await client.PostAsJsonAsync("/api/products", new
        {
            name = "Producto demo",
            sku = "DEMO-001",
            price = 10000m,
            cost = 5000m,
            isActive = true,
            trackStock = true,
            stock = 1,
            minStock = 0
        });
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        using var error = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        Assert.Equal("demo_read_only", error.RootElement.GetProperty("code").GetString());

        // Logging in again reuses the single read-only visitor user.
        var second = await client.PostAsync("/api/auth/demo", null);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        using var scope = factory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.TenantBypass = true;
        var visitors = db.Users.Where(u => u.TenantId == tenantId && u.Email == DemoAccount.Email).ToList();
        Assert.Single(visitors);
        Assert.Equal(UserRole.Admin, visitors[0].Role);
    }

    private static async Task<Guid> SeedDemoTenantAsync(NexComerceApiFactory factory)
    {
        using var scope = factory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.TenantBypass = true;
        var tenant = new Tenant
        {
            Name = "Empire Store",
            Slug = DemoAccount.TenantSlug,
            Email = "demo@nexcomerce.app",
            Plan = Plan.Growth,
            IsActive = true
        };
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync();
        return tenant.Id;
    }
}
