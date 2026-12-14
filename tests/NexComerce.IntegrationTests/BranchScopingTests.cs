using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NexComerce.Domain.Common;
using NexComerce.Domain.Tenancy;
using NexComerce.Infrastructure.Persistence;
using NexComerce.Infrastructure.Security;
using Xunit;

namespace NexComerce.IntegrationTests;

public sealed class BranchScopingTests
{
    [Fact]
    public async Task Scoped_cashier_only_sells_and_reads_their_own_branch()
    {
        using var factory = new NexComerceApiFactory();
        using var client = factory.CreateApiClient();
        var owner = await RegisterAsync(client, "owner@branch-sales.com", "Sedes Ventas");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", owner.Token);

        var productId = await CreateProductAsync(client, "Camiseta Negra", "CAM-NEGRA");
        var branches = await GetBranchesAsync(client);
        var main = branches.Single(b => b.IsMain);
        var north = await CreateBranchAsync(client, "Sucursal Norte", "NORTE");

        await SeedCashierAsync(factory, owner.Tenant.Id, north, "cashier@branch-sales.com");

        // The owner can sell in any branch.
        var ownerSale = await CreateSaleAsync(client, productId, main.Id);
        Assert.Equal(HttpStatusCode.Created, ownerSale.StatusCode);

        using var cashierClient = factory.CreateApiClient();
        cashierClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await LoginAsync(cashierClient, "cashier@branch-sales.com"));

        // Trying to sell in another store is rejected.
        var crossBranch = await CreateSaleAsync(cashierClient, productId, main.Id);
        Assert.Equal(HttpStatusCode.Forbidden, crossBranch.StatusCode);

        // Without an explicit branch the sale lands on the cashier's store.
        var ownSale = await CreateSaleAsync(cashierClient, productId, null);
        Assert.Equal(HttpStatusCode.Created, ownSale.StatusCode);
        using (var payload = JsonDocument.Parse(await ownSale.Content.ReadAsStringAsync()))
            Assert.Equal(north, payload.RootElement.GetProperty("branchId").GetGuid());

        // Listing sales never leaks the owner's main-branch sale.
        var list = await cashierClient.GetFromJsonAsync<JsonElement>("/api/sales");
        var items = list.GetProperty("items").EnumerateArray().ToList();
        Assert.NotEmpty(items);
        Assert.All(items, sale => Assert.Equal("Sucursal Norte", sale.GetProperty("branchName").GetString()));
    }

    [Fact]
    public async Task Scoped_cashier_cannot_read_or_update_other_branch_expenses()
    {
        using var factory = new NexComerceApiFactory();
        using var client = factory.CreateApiClient();
        var owner = await RegisterAsync(client, "owner@branch-expenses.com", "Sedes Gastos");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", owner.Token);

        var branches = await GetBranchesAsync(client);
        var main = branches.Single(b => b.IsMain);
        var north = await CreateBranchAsync(client, "Sucursal Norte", "NORTE");
        await SeedCashierAsync(factory, owner.Tenant.Id, north, "cashier@branch-expenses.com");

        var ownerExpense = await client.PostAsJsonAsync("/api/expenses", new
        {
            category = "Arriendo",
            description = "Arriendo sede principal",
            amount = 1200000m,
            paymentMethod = "Transfer",
            branchId = main.Id,
            notes = (string?)null,
            isRecurring = false
        });
        Assert.Equal(HttpStatusCode.Created, ownerExpense.StatusCode);
        using var ownerPayload = JsonDocument.Parse(await ownerExpense.Content.ReadAsStringAsync());
        var ownerExpenseId = ownerPayload.RootElement.GetProperty("id").GetGuid();

        using var cashierClient = factory.CreateApiClient();
        cashierClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await LoginAsync(cashierClient, "cashier@branch-expenses.com"));

        // The cashier creates an expense without choosing a branch: it uses their store.
        var cashierExpense = await cashierClient.PostAsJsonAsync("/api/expenses", new
        {
            category = "Insumos",
            description = "Insumos sede norte",
            amount = 50000m,
            paymentMethod = "Cash",
            branchId = (Guid?)null,
            notes = (string?)null,
            isRecurring = false
        });
        Assert.Equal(HttpStatusCode.Created, cashierExpense.StatusCode);
        using (var cashierPayload = JsonDocument.Parse(await cashierExpense.Content.ReadAsStringAsync()))
            Assert.Equal(north, cashierPayload.RootElement.GetProperty("branchId").GetGuid());

        // Reading the list hides the main-branch expense.
        var list = await cashierClient.GetFromJsonAsync<JsonElement>("/api/expenses");
        var ids = list.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("id").GetGuid()).ToList();
        Assert.DoesNotContain(ownerExpenseId, ids);

        // Updating the main-branch expense is a 404 for the cashier.
        var update = await cashierClient.PutAsJsonAsync($"/api/expenses/{ownerExpenseId}", new
        {
            category = "Arriendo",
            description = "Intento cruzado",
            amount = 1m,
            paymentMethod = "Cash",
            branchId = main.Id,
            notes = (string?)null,
            isRecurring = false
        });
        Assert.Equal(HttpStatusCode.NotFound, update.StatusCode);
    }

    private static async Task<Guid> CreateProductAsync(HttpClient client, string name, string sku)
    {
        var response = await client.PostAsJsonAsync("/api/products", new
        {
            name,
            sku,
            price = 45000m,
            cost = 20000m,
            isActive = true,
            trackStock = true,
            stock = 10,
            minStock = 1
        });
        response.EnsureSuccessStatusCode();
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return payload.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<List<BranchPayload>> GetBranchesAsync(HttpClient client)
    {
        var branches = await client.GetFromJsonAsync<List<BranchPayload>>("/api/team/branches");
        Assert.NotNull(branches);
        return branches!;
    }

    private static async Task<Guid> CreateBranchAsync(HttpClient client, string name, string code)
    {
        var response = await client.PostAsJsonAsync("/api/team/branches", new
        {
            name,
            code,
            address = "Calle 1 # 2-3",
            city = "Bogota",
            phone = "+57 300 000 0000",
            isMain = false,
            isActive = true
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return payload.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<HttpResponseMessage> CreateSaleAsync(HttpClient client, Guid productId, Guid? branchId) =>
        await client.PostAsJsonAsync("/api/sales", new
        {
            customerId = (Guid?)null,
            branchId,
            userId = (Guid?)null,
            items = new[] { new { productId, variantId = (Guid?)null, quantity = 1, unitPrice = (decimal?)null, discount = (decimal?)null } },
            discount = 0m,
            paymentMethod = "Cash",
            paidAmount = (decimal?)null,
            notes = (string?)null,
            channel = "POS"
        });

    [Fact]
    public async Task Scoped_manager_cannot_see_other_branches_or_escalate_roles()
    {
        using var factory = new NexComerceApiFactory();
        using var client = factory.CreateApiClient();
        var owner = await RegisterAsync(client, "owner@branch-manager.com", "Sedes Gerencia");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", owner.Token);

        var branches = await GetBranchesAsync(client);
        var main = branches.Single(b => b.IsMain);
        var north = await CreateBranchAsync(client, "Sucursal Norte", "NORTE");
        await SeedUserAsync(factory, owner.Tenant.Id, north, "manager@branch-manager.com", UserRole.Manager,
            "employees.manage,sales.manage", "Manager123!");

        using var managerClient = factory.CreateApiClient();
        managerClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await LoginAsync(managerClient, "manager@branch-manager.com", "Manager123!"));

        // Branch listing is limited to the manager's store.
        var visible = await GetBranchesAsync(managerClient);
        Assert.Single(visible);
        Assert.Equal(north, visible[0].Id);

        // The manager cannot create or edit branches.
        var createBranch = await managerClient.PostAsJsonAsync("/api/team/branches", new
        {
            name = "Sucursal Pirata", code = "PIRATA", address = "X", city = "Y", phone = "Z", isMain = false, isActive = true
        });
        Assert.Equal(HttpStatusCode.Forbidden, createBranch.StatusCode);

        // The manager cannot update or deactivate branches either.
        var updateBranch = await managerClient.PutAsJsonAsync($"/api/team/branches/{main.Id}", new
        {
            name = "Principal", code = main.Code, address = "X", city = "Y", phone = "Z", isMain = true, isActive = true
        });
        Assert.Equal(HttpStatusCode.Forbidden, updateBranch.StatusCode);

        // Inviting someone into another branch is rejected.
        var crossInvite = await managerClient.PostAsJsonAsync("/api/team/invitations", new
        {
            fullName = "Invitado Cruzado",
            email = "cross@branch-manager.com",
            role = "Cashier",
            branchId = main.Id,
            phone = (string?)null,
            permissions = Array.Empty<string>()
        });
        Assert.Equal(HttpStatusCode.Forbidden, crossInvite.StatusCode);

        // Inviting an Admin (privilege escalation) is rejected.
        var adminInvite = await managerClient.PostAsJsonAsync("/api/team/invitations", new
        {
            fullName = "Admin Pirata",
            email = "admin@branch-manager.com",
            role = "Admin",
            branchId = (Guid?)null,
            phone = (string?)null,
            permissions = Array.Empty<string>()
        });
        Assert.Equal(HttpStatusCode.Forbidden, adminInvite.StatusCode);
    }

    private static async Task<Guid> SeedCashierAsync(NexComerceApiFactory factory, Guid tenantId, Guid branchId, string email) =>
        await SeedUserAsync(factory, tenantId, branchId, email, UserRole.Cashier,
            "sales.manage,expenses.manage,inventory.manage", "Cashier123!");

    private static async Task<Guid> SeedUserAsync(NexComerceApiFactory factory, Guid tenantId, Guid branchId, string email,
        UserRole role, string permissions, string password)
    {
        using var scope = factory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.TenantBypass = true;
        var user = new User
        {
            TenantId = tenantId,
            FullName = "Usuario de Sede",
            Email = email,
            PasswordHash = PasswordHasher.Hash(password),
            Role = role,
            BranchId = branchId,
            Permissions = permissions,
            IsActive = true,
            EmailVerifiedAt = DateTime.UtcNow
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }

    private static async Task<string> LoginAsync(HttpClient client, string email, string password = "Cashier123!")
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email,
            password,
            rememberMe = false
        });
        response.EnsureSuccessStatusCode();
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return payload.RootElement.GetProperty("token").GetString()!;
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
    private sealed record BranchPayload(Guid Id, string Name, string Code, bool IsMain);
}
