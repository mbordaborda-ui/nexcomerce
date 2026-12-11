using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NexComerce.Infrastructure.Persistence;

namespace NexComerce.IntegrationTests;

/// <summary>
/// Boots the real API with an isolated in-memory database per factory instance.
/// Runtime services, middleware, filters and endpoint wiring stay untouched.
/// </summary>
public sealed class NexComerceApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = $"nexcomerce-tests-{Guid.NewGuid():N}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:Provider"] = "InMemory",
                ["Seed:Enabled"] = "false",
                ["Jwt:Key"] = "integration-tests-key-with-at-least-64-characters-0123456789abcdef",
                ["Jwt:ExpirationMinutes"] = "30",
                ["Auth:MaxFailedAttempts"] = "5",
                ["Auth:LockoutMinutes"] = "15",
                ["Email:Provider"] = "Log",
                ["Email:FrontendUrl"] = "http://localhost:5173",
                ["Cors:Origins:0"] = "http://localhost:5173"
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<AppDbContext>();
            services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(_databaseName));
        });
    }

    public HttpClient CreateApiClient() => CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,
        HandleCookies = true
    });

    public IServiceScope CreateScope() => Services.CreateScope();
}
