using Microsoft.EntityFrameworkCore;
using NexComerce.Api.Contracts;
using NexComerce.Api.Infrastructure;
using NexComerce.Domain.Common;
using NexComerce.Domain.WhatsApp;
using NexComerce.Infrastructure.Persistence;
using NexComerce.Infrastructure.Security;

namespace NexComerce.Api.Endpoints;

/// <summary>
/// Menu configuration (categories, dishes and optional PDF) used by the WhatsApp bot
/// when a customer asks for the menu. Tenant-scoped through the standard EF filters.
/// </summary>
public static class WhatsAppMenuEndpoints
{
    private const int MaxPdfBytes = 5 * 1024 * 1024;

    public static void MapWhatsAppMenuEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/whatsapp/menu").WithTags("WhatsApp Menú").RequireAuthorization()
            .RequirePermission(Permissions.WhatsAppManage);

        group.MapGet("", async (AppDbContext db, HttpContext http, IConfiguration config) =>
        {
            var account = await GetOrCreateAccount(db);
            var categories = await LoadCategoriesAsync(db);
            return Results.Ok(ToMenuDto(account, categories, ResolveBaseUrl(http, config)));
        });

        // ── Categories ──────────────────────────────────────────────────────
        group.MapPost("/categories", async (SaveMenuCategoryRequest request, AppDbContext db) =>
        {
            var category = new MenuCategory
            {
                Name = Guard.Require(request.Name, "El nombre de la categoría es obligatorio."),
                Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
                Position = request.Position,
                IsActive = request.IsActive
            };
            db.MenuCategories.Add(category);
            await db.SaveChangesAsync();
            return Results.Created($"/api/whatsapp/menu/categories/{category.Id}",
                new MenuCategoryDto(category.Id, category.Name, category.Description, category.Position, category.IsActive, []));
        }).RequirePermission(Permissions.WhatsAppManage);

        group.MapPut("/categories/{id:guid}", async (Guid id, SaveMenuCategoryRequest request, AppDbContext db) =>
        {
            var category = await db.MenuCategories.FirstOrDefaultAsync(c => c.Id == id)
                ?? throw new ApiException("Categoría de menú no encontrada.", 404);
            category.Name = Guard.Require(request.Name, "El nombre de la categoría es obligatorio.");
            category.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
            category.Position = request.Position;
            category.IsActive = request.IsActive;
            await db.SaveChangesAsync();
            var items = await db.MenuItems.Where(i => i.CategoryId == id).ToListAsync();
            return Results.Ok(ToCategoryDto(category, items));
        }).RequirePermission(Permissions.WhatsAppManage);

        group.MapDelete("/categories/{id:guid}", async (Guid id, AppDbContext db) =>
        {
            var category = await db.MenuCategories.Include(c => c.Items).FirstOrDefaultAsync(c => c.Id == id)
                ?? throw new ApiException("Categoría de menú no encontrada.", 404);
            if (category.Items.Count > 0) db.MenuItems.RemoveRange(category.Items);
            db.MenuCategories.Remove(category);
            await db.SaveChangesAsync();
            return Results.Ok(new { message = "Categoría eliminada." });
        }).RequirePermission(Permissions.WhatsAppManage);

        // ── Items ───────────────────────────────────────────────────────────
        group.MapPost("/items", async (SaveMenuItemRequest request, AppDbContext db) =>
        {
            var category = await db.MenuCategories.FirstOrDefaultAsync(c => c.Id == request.CategoryId)
                ?? throw new ApiException("Categoría de menú no encontrada.", 404);
            if (request.Price < 0) Guard.BadRequest("El precio no puede ser negativo.");
            var item = new MenuItem
            {
                CategoryId = category.Id,
                Name = Guard.Require(request.Name, "El nombre del ítem es obligatorio."),
                Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
                Price = request.Price,
                IsAvailable = request.IsAvailable,
                Position = request.Position,
                Tags = string.IsNullOrWhiteSpace(request.Tags) ? null : request.Tags.Trim()
            };
            db.MenuItems.Add(item);
            await db.SaveChangesAsync();
            return Results.Created($"/api/whatsapp/menu/items/{item.Id}", ToItemDto(item));
        }).RequirePermission(Permissions.WhatsAppManage);

        group.MapPut("/items/{id:guid}", async (Guid id, SaveMenuItemRequest request, AppDbContext db) =>
        {
            var item = await db.MenuItems.FirstOrDefaultAsync(i => i.Id == id)
                ?? throw new ApiException("Ítem de menú no encontrado.", 404);
            if (!await db.MenuCategories.AnyAsync(c => c.Id == request.CategoryId))
                throw new ApiException("Categoría de menú no encontrada.", 404);
            if (request.Price < 0) Guard.BadRequest("El precio no puede ser negativo.");
            item.CategoryId = request.CategoryId;
            item.Name = Guard.Require(request.Name, "El nombre del ítem es obligatorio.");
            item.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
            item.Price = request.Price;
            item.IsAvailable = request.IsAvailable;
            item.Position = request.Position;
            item.Tags = string.IsNullOrWhiteSpace(request.Tags) ? null : request.Tags.Trim();
            await db.SaveChangesAsync();
            return Results.Ok(ToItemDto(item));
        }).RequirePermission(Permissions.WhatsAppManage);

        group.MapDelete("/items/{id:guid}", async (Guid id, AppDbContext db) =>
        {
            var item = await db.MenuItems.FirstOrDefaultAsync(i => i.Id == id)
                ?? throw new ApiException("Ítem de menú no encontrado.", 404);
            db.MenuItems.Remove(item);
            await db.SaveChangesAsync();
            return Results.Ok(new { message = "Ítem eliminado." });
        }).RequirePermission(Permissions.WhatsAppManage);

        // ── Settings ────────────────────────────────────────────────────────
        group.MapPut("/settings", async (SaveMenuSettingsRequest request, AppDbContext db, HttpContext http, IConfiguration config) =>
        {
            var account = await GetOrCreateAccount(db);
            account.MenuEnabled = request.MenuEnabled;
            account.SendMenuPdf = request.SendMenuPdf;
            if (!string.IsNullOrWhiteSpace(request.MenuPdfCaption))
                account.MenuPdfCaption = request.MenuPdfCaption.Trim();
            await db.SaveChangesAsync();
            var categories = await LoadCategoriesAsync(db);
            return Results.Ok(ToMenuDto(account, categories, ResolveBaseUrl(http, config)));
        }).RequirePermission(Permissions.WhatsAppManage);

        // ── PDF ─────────────────────────────────────────────────────────────
        group.MapPost("/pdf", async (UploadMenuPdfRequest request, AppDbContext db, HttpContext http, IConfiguration config) =>
        {
            var account = await GetOrCreateAccount(db);
            if (string.IsNullOrWhiteSpace(request.ContentBase64)) Guard.BadRequest("Selecciona un archivo PDF.");

            byte[] bytes;
            try
            {
                bytes = Convert.FromBase64String(request.ContentBase64.Trim());
            }
            catch (FormatException)
            {
                Guard.BadRequest("El archivo no es un PDF válido.");
                return Results.BadRequest();
            }

            if (bytes.Length == 0) Guard.BadRequest("El archivo está vacío.");
            if (bytes.Length > MaxPdfBytes) Guard.BadRequest("El PDF no puede superar 5 MB.");
            if (bytes.Length < 5 || bytes[0] != '%' || bytes[1] != 'P' || bytes[2] != 'D' || bytes[3] != 'F' || bytes[4] != '-')
                Guard.BadRequest("El archivo no es un PDF válido.");

            var name = string.IsNullOrWhiteSpace(request.FileName) ? "menu.pdf" : Path.GetFileName(request.FileName.Trim());
            if (string.IsNullOrWhiteSpace(name)) name = "menu.pdf";
            if (!name.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) name += ".pdf";
            if (name.Length > 120) name = name[^120..];

            var token = SecureToken.Create(24);
            var baseUrl = ResolveBaseUrl(http, config);
            account.MenuPdfContent = bytes;
            account.MenuPdfFileName = name;
            account.MenuPdfToken = token;
            account.MenuPdfUrl = $"{baseUrl}/api/public/menu/{token}";
            await db.SaveChangesAsync();
            var categories = await LoadCategoriesAsync(db);
            return Results.Ok(ToMenuDto(account, categories, baseUrl));
        }).RequirePermission(Permissions.WhatsAppManage);

        group.MapDelete("/pdf", async (AppDbContext db, HttpContext http, IConfiguration config) =>
        {
            var account = await GetOrCreateAccount(db);
            account.MenuPdfContent = null;
            account.MenuPdfToken = null;
            account.MenuPdfFileName = null;
            account.MenuPdfUrl = null;
            await db.SaveChangesAsync();
            var categories = await LoadCategoriesAsync(db);
            return Results.Ok(ToMenuDto(account, categories, ResolveBaseUrl(http, config)));
        }).RequirePermission(Permissions.WhatsAppManage);

        group.MapPut("/pdf-url", async (SaveMenuPdfUrlRequest request, AppDbContext db, HttpContext http, IConfiguration config) =>
        {
            var account = await GetOrCreateAccount(db);
            var url = request.Url?.Trim();
            if (string.IsNullOrWhiteSpace(url)) Guard.BadRequest("Ingresa la URL del PDF del menú.");
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
                Guard.BadRequest("La URL del menú debe ser una dirección http(s) válida.");

            account.MenuPdfContent = null;
            account.MenuPdfToken = null;
            account.MenuPdfUrl = url;
            var fileName = Path.GetFileName(uri.AbsolutePath);
            account.MenuPdfFileName = string.IsNullOrWhiteSpace(fileName) ? "menu.pdf" : fileName;
            await db.SaveChangesAsync();
            var categories = await LoadCategoriesAsync(db);
            return Results.Ok(ToMenuDto(account, categories, ResolveBaseUrl(http, config)));
        }).RequirePermission(Permissions.WhatsAppManage);

        // Public download used by Meta to fetch the menu PDF when sending a document message.
        app.MapGet("/api/public/menu/{token}", async (string token, AppDbContext db) =>
        {
            if (string.IsNullOrWhiteSpace(token) || token.Length > 120) return Results.NotFound();
            var account = await db.WhatsAppAccounts.IgnoreQueryFilters()
                .FirstOrDefaultAsync(a => a.MenuPdfToken == token && a.MenuPdfContent != null);
            if (account?.MenuPdfContent is null || account.MenuPdfContent.Length == 0) return Results.NotFound();
            return Results.File(account.MenuPdfContent, "application/pdf", enableRangeProcessing: true);
        }).AllowAnonymous();
    }

    private static async Task<WhatsAppAccount> GetOrCreateAccount(AppDbContext db)
    {
        var account = await db.WhatsAppAccounts.FirstOrDefaultAsync();
        if (account is not null) return account;
        account = new WhatsAppAccount
        {
            IsEnabled = false,
            AiEnabled = true,
            VerifyToken = Guid.NewGuid().ToString("N")
        };
        db.WhatsAppAccounts.Add(account);
        await db.SaveChangesAsync();
        return account;
    }

    private static async Task<List<MenuCategory>> LoadCategoriesAsync(AppDbContext db) =>
        await db.MenuCategories.AsNoTracking().Include(c => c.Items).ToListAsync();

    private static string ResolveBaseUrl(HttpContext http, IConfiguration config)
    {
        var baseUrl = config["App:PublicUrl"]?.Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl)) baseUrl = $"{http.Request.Scheme}://{http.Request.Host}";
        return baseUrl;
    }

    private static WhatsAppMenuDto ToMenuDto(WhatsAppAccount account, List<MenuCategory> categories, string baseUrl)
    {
        var hasUploaded = account.MenuPdfContent is { Length: > 0 } && !string.IsNullOrWhiteSpace(account.MenuPdfToken);
        var pdfUrl = hasUploaded
            ? $"{baseUrl}/api/public/menu/{account.MenuPdfToken}"
            : string.IsNullOrWhiteSpace(account.MenuPdfUrl) ? null : account.MenuPdfUrl;
        var pdfMode = hasUploaded ? "uploaded" : string.IsNullOrWhiteSpace(account.MenuPdfUrl) ? "none" : "url";
        return new WhatsAppMenuDto(
            account.MenuEnabled,
            account.SendMenuPdf,
            account.MenuPdfCaption,
            pdfMode,
            account.MenuPdfFileName,
            account.MenuPdfContent?.LongLength,
            pdfUrl,
            categories.OrderBy(c => c.Position).ThenBy(c => c.Name)
                .Select(c => ToCategoryDto(c, c.Items.ToList())).ToList());
    }

    private static MenuCategoryDto ToCategoryDto(MenuCategory category, List<MenuItem> items) => new(
        category.Id, category.Name, category.Description, category.Position, category.IsActive,
        items.OrderBy(i => i.Position).ThenBy(i => i.Name).Select(ToItemDto).ToList());

    private static MenuItemDto ToItemDto(MenuItem item) => new(
        item.Id, item.CategoryId, item.Name, item.Description, item.Price, item.IsAvailable, item.Position, item.Tags);
}
