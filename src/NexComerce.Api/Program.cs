using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using NexComerce.Api.Endpoints;
using NexComerce.Api.Infrastructure;
using NexComerce.Api.Middleware;
using NexComerce.Domain.Common;
using NexComerce.Infrastructure;
using NexComerce.Infrastructure.Persistence;
using NexComerce.Infrastructure.Security;
using NexComerce.Infrastructure.Tenancy;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
var isProduction = builder.Environment.IsProduction();

builder.Services.AddNexComerceInfrastructure(builder.Configuration);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<CurrentUser>();
builder.Services.AddScoped<AuthCookieService>();
builder.Services.AddProblemDetails();

// ── Forwarded headers (Render/Netlify/any reverse proxy) ────────────────────
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// ── JWT authentication ──────────────────────────────────────────────────────
var jwtOptions = builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Key)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = ClaimTypes.Name,
            RoleClaimType = ClaimTypes.Role
        };
    });
builder.Services.AddAuthorization();

// ── CORS: explicit origins + credentials (cookies), never wildcard ──────────
var corsOrigins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [];
if (corsOrigins.Length == 0 && builder.Environment.IsDevelopment())
{
    corsOrigins = ["http://localhost:5173", "http://localhost:4173"];
}
builder.Services.AddCors(options =>
{
    options.AddPolicy("frontend", policy =>
    {
        if (corsOrigins.Length > 0)
        {
            policy.WithOrigins(corsOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        }
    });
});

// ── Rate limiting for auth endpoints ────────────────────────────────────────
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 30,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

builder.Services.AddOpenApi();
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
});

var app = builder.Build();

if (isProduction) ValidateConfiguration(app.Configuration, app.Logger);

app.UseForwardedHeaders();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseMiddleware<ApiExceptionMiddleware>();

if (isProduction)
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseCors("frontend");
app.UseRateLimiter();
app.UseAuthentication();

// Resolve the tenant from the signed JWT into the ambient context used by every query filter.
app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true)
    {
        var claim = context.User.FindFirstValue("tenant_id");
        if (Guid.TryParse(claim, out var tenantId))
            context.RequestServices.GetRequiredService<ITenantContext>().SetTenant(tenantId);
    }
    await next();
});

// Refresh role, branch and permissions from the database on every authenticated request.
// This makes permission changes, security-stamp resets and deactivations effective immediately.
app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true &&
        Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
    {
        var db = context.RequestServices.GetRequiredService<AppDbContext>();
        var user = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Include(u => u.Tenant)
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user is null || !user.IsActive || user.Tenant is null || !user.Tenant.IsActive)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { message = "Tu usuario ya no está activo. Contacta al administrador." });
            return;
        }

        // A rotated (or missing) security stamp invalidates previously issued access tokens.
        var stamp = context.User.FindFirstValue("security_stamp");
        if (string.IsNullOrEmpty(stamp) || stamp != user.SecurityStamp)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { message = "Tu sesión ya no es válida. Inicia sesión de nuevo." });
            return;
        }

        var claims = context.User.Claims
            .Where(c => c.Type is not ("permissions" or "branch_id" or ClaimTypes.Role or ClaimTypes.Name or ClaimTypes.Email))
            .ToList();
        claims.Add(new Claim("permissions", string.Join(',', user.PermissionList())));
        claims.Add(new Claim(ClaimTypes.Role, user.Role.ToString()));
        claims.Add(new Claim(ClaimTypes.Name, user.FullName));
        claims.Add(new Claim(ClaimTypes.Email, user.Email));
        if (user.BranchId.HasValue) claims.Add(new Claim("branch_id", user.BranchId.Value.ToString()));

        context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, context.User.Identity.AuthenticationType ?? "Bearer"));

        // Pin the query filters to the user's store: owners and admins see every branch,
        // everyone else assigned to a branch is confined to it.
        var branchContext = context.RequestServices.GetRequiredService<IBranchContext>();
        if (user.Role is not (UserRole.Owner or UserRole.Admin) && user.BranchId.HasValue)
            branchContext.SetBranch(user.BranchId.Value);
        else
            branchContext.Clear();
    }
    await next();
});

// An expired trial keeps the data readable but blocks new writes until a plan is picked.
app.UseMiddleware<DemoReadOnlyMiddleware>();
app.UseMiddleware<TrialEnforcementMiddleware>();

app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference("/docs", options => options.WithTitle("NexComerce API"));
}

// When the SPA is bundled in wwwroot, "/" must render the app instead of the API banner.
var spaRoot = Path.Combine(app.Environment.ContentRootPath, "wwwroot");
var hasSpa = Directory.Exists(spaRoot) && File.Exists(Path.Combine(spaRoot, "index.html"));

if (!hasSpa)
{
    app.MapGet("/", () => Results.Ok(new
    {
        name = "NexComerce API",
        version = "1.0.0",
        status = "ok",
        docs = "/docs",
        health = "/health"
    })).AllowAnonymous();
}

app.MapGet("/health", async (AppDbContext db) =>
{
    var canConnect = db.Database.IsInMemory() || await db.Database.CanConnectAsync();
    return canConnect
        ? Results.Ok(new { status = "healthy", database = db.Database.ProviderName, timestamp = DateTime.UtcNow })
        : Results.Json(new { status = "unhealthy" }, statusCode: 503);
}).AllowAnonymous();

app.MapGet("/health/live", () => Results.Ok(new { status = "live", timestamp = DateTime.UtcNow })).AllowAnonymous();
app.MapGet("/health/ready", async (AppDbContext db) =>
{
    var canConnect = db.Database.IsInMemory() || await db.Database.CanConnectAsync();
    return canConnect
        ? Results.Ok(new { status = "ready", database = db.Database.ProviderName, timestamp = DateTime.UtcNow })
        : Results.Json(new { status = "not_ready" }, statusCode: 503);
}).AllowAnonymous();

app.MapAuthEndpoints();
app.MapTenantEndpoints();
app.MapTeamEndpoints();
app.MapCatalogEndpoints();
app.MapOperationsEndpoints();
app.MapOperationsPlusEndpoints();
app.MapBillingEndpoints();
app.MapReportEndpoints();
app.MapWhatsAppEndpoints();
app.MapWhatsAppMenuEndpoints();

// Serve the built SPA when it is published inside wwwroot (single-service deployment).
if (hasSpa)
{
    app.UseDefaultFiles();
    app.UseStaticFiles();
    app.MapFallbackToFile("index.html");
}

await InitializeDatabaseAsync(app);

app.Run();

static async Task InitializeDatabaseAsync(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");

    if (db.Database.IsInMemory())
    {
        await db.Database.EnsureCreatedAsync();
        logger.LogInformation("In-memory database ready (development mode).");
    }
    else
    {
        await db.Database.MigrateAsync();
        logger.LogInformation("PostgreSQL migrations applied.");
    }

    if (app.Configuration.GetValue("Seed:Enabled", true))
    {
        await DbSeeder.SeedAsync(db);
        logger.LogInformation("Seed data verified.");
    }
}

static void ValidateConfiguration(IConfiguration config, ILogger logger)
{
    var errors = new List<string>();

    var jwtKey = config["Jwt:Key"] ?? string.Empty;
    if (jwtKey.Length < 64 || jwtKey.Contains("CHANGE_THIS", StringComparison.OrdinalIgnoreCase))
        errors.Add("Jwt:Key debe ser un secreto aleatorio de al menos 64 caracteres.");

    var encryptionKey = config["WhatsApp:EncryptionKey"] ?? string.Empty;
    if (encryptionKey.Length < 32 || encryptionKey.Contains("CHANGE_", StringComparison.OrdinalIgnoreCase))
        errors.Add("WhatsApp:EncryptionKey debe ser un secreto aleatorio de al menos 32 caracteres.");

    var frontendUrl = config["App:FrontendUrl"] ?? string.Empty;
    if (string.IsNullOrWhiteSpace(frontendUrl) || !Uri.TryCreate(frontendUrl, UriKind.Absolute, out _))
        errors.Add("App:FrontendUrl debe ser una URL absoluta pública.");

    var emailFrontendUrl = config["Email:FrontendUrl"] ?? string.Empty;
    if (string.IsNullOrWhiteSpace(emailFrontendUrl) || !Uri.TryCreate(emailFrontendUrl, UriKind.Absolute, out _) ||
        emailFrontendUrl.Contains("localhost", StringComparison.OrdinalIgnoreCase))
        errors.Add("Email:FrontendUrl debe ser la URL pública usada en los enlaces de correo.");

    var origins = config.GetSection("Cors:Origins").Get<string[]>() ?? [];
    if (origins.Length == 0)
        errors.Add("Cors:Origins debe declarar los orígenes permitidos en producción.");

    var emailProvider = config["Email:Provider"] ?? "Log";
    if (emailProvider.Equals("Log", StringComparison.OrdinalIgnoreCase))
        errors.Add("Email:Provider no puede ser 'Log' en producción.");
    if (emailProvider.Equals("Resend", StringComparison.OrdinalIgnoreCase) &&
        string.IsNullOrWhiteSpace(config["Email:ApiKey"]))
        errors.Add("Email:ApiKey es obligatoria cuando Email:Provider es 'Resend'.");

    if (errors.Count > 0)
    {
        foreach (var error in errors) logger.LogCritical("Configuración inválida: {Error}", error);
        throw new InvalidOperationException(
            "La configuración de producción es insegura:\n- " + string.Join("\n- ", errors));
    }
}

public partial class Program;
