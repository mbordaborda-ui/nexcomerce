using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexComerce.Domain.Catalog;
using NexComerce.Domain.Common;
using NexComerce.Domain.Tenancy;
using NexComerce.Domain.WhatsApp;
using NexComerce.Infrastructure.Persistence;

namespace NexComerce.Infrastructure.WhatsApp;

public sealed class WhatsAppOptions
{
    public string GraphBaseUrl { get; set; } = "https://graph.facebook.com/v21.0";
    public string AiBaseUrl { get; set; } = "https://api.openai.com/v1";
    public string? AiApiKey { get; set; }
    public string AiModel { get; set; } = "gpt-4o-mini";
    public string EncryptionKey { get; set; } = "nexcomerce-secrets-development-key-2026";
    /// <summary>Public API origin used to build links Meta can download (e.g. the menu PDF).</summary>
    public string? PublicUrl { get; set; }
}

/// <summary>AES-GCM protection for provider tokens so they are never stored in plain text.</summary>
public sealed class SecretProtector(string key)
{
    private readonly byte[] _key = SHA256.HashData(Encoding.UTF8.GetBytes(key));

    public string Protect(string value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var nonce = RandomNumberGenerator.GetBytes(12);
        var plain = Encoding.UTF8.GetBytes(value);
        var cipher = new byte[plain.Length];
        var tag = new byte[16];
        using var aes = new AesGcm(_key, 16);
        aes.Encrypt(nonce, plain, cipher, tag);
        return "enc:" + Convert.ToBase64String([.. nonce, .. tag, .. cipher]);
    }

    public string Unprotect(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        if (!value.StartsWith("enc:")) return value;
        try
        {
            var raw = Convert.FromBase64String(value[4..]);
            var nonce = raw[..12];
            var tag = raw[12..28];
            var cipher = raw[28..];
            var plain = new byte[cipher.Length];
            using var aes = new AesGcm(_key, 16);
            aes.Decrypt(nonce, cipher, tag, plain);
            return Encoding.UTF8.GetString(plain);
        }
        catch
        {
            return string.Empty;
        }
    }
}

public record SendResult(bool Sent, bool Simulated, string? ExternalId, string? Error);

public sealed class WhatsAppSender(HttpClient http, SecretProtector protector, WhatsAppOptions options)
{
    public async Task<SendResult> SendTextAsync(WhatsAppAccount account, string to, string body, CancellationToken ct = default)
    {
        var token = protector.Unprotect(account.AccessToken);
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(account.PhoneNumberId))
        {
            // No Meta credentials configured yet: the message stays in the inbox as "simulated".
            return new SendResult(false, true, null, null);
        }

        // Meta expects a wa_id made only of digits (no +, spaces or dashes).
        var recipient = new string((to ?? string.Empty).Where(char.IsDigit).ToArray());
        if (string.IsNullOrWhiteSpace(recipient))
            return new SendResult(false, false, null, "Número de destino inválido.");

        // Cloud API text messages are limited to 4096 characters.
        var text = (body ?? string.Empty).Trim();
        if (text.Length == 0)
            return new SendResult(false, false, null, "El mensaje está vacío.");
        if (text.Length > 4096) text = text[..4096];

        var payload = new
        {
            messaging_product = "whatsapp",
            recipient_type = "individual",
            to = recipient,
            type = "text",
            text = new { preview_url = false, body = text }
        };
        return await PostAsync(account, token, payload, ct);
    }

    /// <summary>Sends a document (e.g. the menu PDF) from a public HTTPS link Meta can download.</summary>
    public async Task<SendResult> SendDocumentAsync(WhatsAppAccount account, string to, string link, string fileName,
        string? caption, CancellationToken ct = default)
    {
        var token = protector.Unprotect(account.AccessToken);
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(account.PhoneNumberId))
            return new SendResult(false, true, null, null);

        var recipient = new string((to ?? string.Empty).Where(char.IsDigit).ToArray());
        if (string.IsNullOrWhiteSpace(recipient))
            return new SendResult(false, false, null, "Número de destino inválido.");
        if (!Uri.TryCreate(link, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            return new SendResult(false, false, null, "El enlace del documento no es válido.");

        var safeName = string.IsNullOrWhiteSpace(fileName) ? "menu.pdf" : fileName.Trim();
        if (safeName.Length > 120) safeName = safeName[..120];
        var safeCaption = (caption ?? string.Empty).Trim();
        if (safeCaption.Length > 1024) safeCaption = safeCaption[..1024];

        var document = new Dictionary<string, object>
        {
            ["link"] = link,
            ["filename"] = safeName
        };
        if (!string.IsNullOrWhiteSpace(safeCaption)) document["caption"] = safeCaption;

        var payload = new
        {
            messaging_product = "whatsapp",
            recipient_type = "individual",
            to = recipient,
            type = "document",
            document
        };
        return await PostAsync(account, token, payload, ct);
    }

    private async Task<SendResult> PostAsync(WhatsAppAccount account, string token, object payload, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{options.GraphBaseUrl}/{account.PhoneNumberId}/messages")
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        try
        {
            var response = await http.SendAsync(request, ct);
            var json = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
                return new SendResult(false, false, null, $"Meta API {(int)response.StatusCode}: {json}");

            using var doc = JsonDocument.Parse(json);
            var id = doc.RootElement.TryGetProperty("messages", out var messages) && messages.GetArrayLength() > 0
                ? messages[0].GetProperty("id").GetString()
                : null;
            return new SendResult(true, false, id, null);
        }
        catch (Exception ex)
        {
            return new SendResult(false, false, null, ex.Message);
        }
    }
}

public record BotProduct(Guid Id, string Name, decimal Price, int Stock, string? ImageUrl, string? Sku);
public record BotReply(string Reply, string Intent, bool Handoff, IReadOnlyList<BotProduct> Products,
    string? DocumentUrl = null, string? DocumentFileName = null);

/// <summary>
/// Personalized business assistant. It replies from FAQs and the catalog, and can delegate
/// free-form answers to the tenant's own AI provider (OpenAI-compatible) when configured.
/// </summary>
public sealed class WhatsAppBot(AppDbContext db, AiChatClient ai, SecretProtector protector, WhatsAppOptions options)
{
    private static readonly string[] MenuKeywords =
    [
        "menu", "menus", "carta", "carta de precios", "plato", "platos", "comida", "comidas", "comer", "bebida",
        "bebidas", "postre", "postres", "desayuno", "desayunos", "almuerzo", "almuerzos", "cena", "cenas",
        "restaurante", "cafeteria", "algo para comer", "que tienen para comer", "que hay de comer", "que venden para comer"
    ];

    private static readonly string[] StopWords =
    [
        "de","la","el","los","las","que","cuanto","cuánto","vale","precio","precios","tienen","tienes","hay","disponible",
        "disponibles","busco","quiero","comprar","compro","un","una","unos","unas","y","en","del","para","por","con","me",
        "mi","talla","color","hola","buenas","tardes","noches","dias","días","favor","porfa","necesito","saber","esta","este",
        "producto","productos","cuesta","sale","venden","vende","tienen?","the","a","es","son","como","cómo","donde","dónde"
    ];

    private static readonly string[] DefaultHandoffKeywords =
        ["asesor","humano","persona real","agente","vendedor","hablar con alguien","atencion al cliente","atencion humana"];

    private static readonly string[] DefaultOptOutKeywords =
        ["baja","stop","no molestar","cancelar","no escribir","no gracias"];

    public static string Normalize(string value)
    {
        var normalized = value.Trim().ToLowerInvariant()
            .Replace("á", "a").Replace("é", "e").Replace("í", "i").Replace("ó", "o").Replace("ú", "u")
            .Replace("ü", "u").Replace("ñ", "n");
        var sb = new StringBuilder(normalized.Length);
        foreach (var c in normalized)
            sb.Append(char.IsLetterOrDigit(c) ? c : ' ');
        return string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private static bool MatchesConfigured(string normalized, string? configured, IEnumerable<string> defaults)
    {
        var keywords = (configured ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(Normalize)
            .Where(k => k.Length > 1)
            .ToList();
        if (keywords.Count == 0) keywords = defaults.Select(Normalize).ToList();
        return keywords.Any(k => normalized.Contains(k, StringComparison.Ordinal));
    }

    public static bool IsOptOut(string normalized, WhatsAppAccount account) =>
        MatchesConfigured(normalized, account.OptOutKeywords, DefaultOptOutKeywords);

    public static bool IsHandoff(string normalized, WhatsAppAccount account) =>
        MatchesConfigured(normalized, account.HandoffKeywords, DefaultHandoffKeywords);

    private static readonly CultureInfo Colombian = CultureInfo.GetCultureInfo("es-CO");

    private static string Money(Tenant tenant, decimal value)
    {
        var whole = value % 1m == 0m;
        return $"{tenant.CurrencySymbol}{value.ToString(whole ? "N0" : "N2", Colombian)}";
    }

    public async Task<BotReply> HandleAsync(WhatsAppAccount account, Tenant tenant, string text, Guid? conversationId = null, CancellationToken ct = default)
    {
        var normalized = Normalize(text ?? string.Empty);

        if (IsHandoff(normalized, account))
            return new BotReply(account.HandoffMessage, "handoff", true, []);

        if (account.MenuEnabled && ContainsMenuIntent(normalized))
        {
            var menuCategories = await db.MenuCategories.AsNoTracking()
                .Include(c => c.Items)
                .Where(c => c.IsActive)
                .OrderBy(c => c.Position).ThenBy(c => c.Name)
                .ToListAsync(ct);
            var hasItems = menuCategories.Any(c => c.Items.Any(i => i.IsAvailable));
            var documentUrl = ResolveMenuDocumentUrl(account);

            if (account.SendMenuPdf && !string.IsNullOrWhiteSpace(documentUrl))
            {
                var caption = string.IsNullOrWhiteSpace(account.MenuPdfCaption)
                    ? "Este es nuestro menú 📋"
                    : account.MenuPdfCaption!;
                return new BotReply(caption, "menu_pdf", false, [], documentUrl, account.MenuPdfFileName ?? "menu.pdf");
            }

            if (hasItems)
            {
                var reply = BuildMenuReply(tenant, menuCategories);
                if (!string.IsNullOrWhiteSpace(documentUrl))
                    reply += $"\n\n📄 También puedes ver el menú en PDF: {documentUrl}";
                return new BotReply(reply, "menu", false, []);
            }

            if (!string.IsNullOrWhiteSpace(documentUrl))
                return new BotReply($"📄 Aquí tienes nuestro menú: {documentUrl}", "menu", false, []);
        }

        if (account.ProductLookupEnabled &&
            ContainsAny(normalized, ["precio", "precios", "cuanto", "cuesta", "vale", "disponible", "disponibilidad", "tienen", "tienes", "busco", "quiero", "comprar", "catalogo", "producto", "audifonos", "camiseta", "zapatos", "vestido", "jean", "smarwatch", "reloj"]))
        {
            var products = await FindProductsAsync(normalized, ct);
            if (products.Count > 0)
                return new BotReply(BuildProductReply(account, tenant, products, normalized), "product", false, products);
        }

        var faqs = await db.WhatsAppFaqs.Where(f => f.IsActive).OrderByDescending(f => f.Priority).ToListAsync(ct);
        foreach (var faq in faqs)
        {
            var keywords = (faq.Keywords ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (keywords.Any(k => k.Length > 2 && normalized.Contains(Normalize(k), StringComparison.Ordinal)))
                return new BotReply(faq.Answer, "faq", false, []);
        }

        if (ContainsAny(normalized, ["horario", "horarios", "abren", "cierran", "abierto", "atienden", "hora"]))
            return new BotReply(account.BusinessHoursText ?? tenant.BusinessHours ?? "Nuestro horario está disponible en la configuración del negocio.", "hours", false, []);
        if (ContainsAny(normalized, ["ubicacion", "direccion", "donde estan", "donde queda", "sede", "local", "mapa"]))
            return new BotReply(account.LocationText ?? tenant.Address ?? "Escríbenos y te compartimos nuestra ubicación.", "location", false, []);
        if (ContainsAny(normalized, ["pago", "pagar", "tarjeta", "nequi", "daviplata", "efectivo", "transferencia"]))
            return new BotReply(account.PaymentMethodsText ?? tenant.PaymentMethods ?? "Aceptamos efectivo y medios digitales.", "payments", false, []);
        if (ContainsAny(normalized, ["servicio", "servicios", "envio", "envios", "domicilio", "garantia", "cambio"]))
            return new BotReply(account.ServicesText ?? "Contamos con envío nacional y atención personalizada.", "services", false, []);
        if (ContainsAny(normalized, ["gracias", "muchas gracias"]))
            return new BotReply("¡Con gusto! 💜 Estamos para ayudarte cuando lo necesites.", "thanks", false, []);
        if (normalized.Split(' ').Length <= 4 && ContainsAny(normalized, ["hola", "buenos dias", "buenas tardes", "buenas noches", "hey", "buen dia"]))
            return new BotReply(account.WelcomeMessage.Replace("{negocio}", tenant.Name), "greeting", false, []);

        if (account.AiEnabled)
        {
            var credentials = ai.Resolve(account, protector);
            if (!string.IsNullOrWhiteSpace(credentials.ApiKey))
            {
                var context = await BuildAiContextAsync(account, tenant, faqs, ct);
                var historyQuery = db.Messages.IgnoreQueryFilters()
                    .Where(m => m.TenantId == tenant.Id && (conversationId == null || m.ConversationId == conversationId));
                var history = await historyQuery
                    .OrderByDescending(m => m.CreatedAt)
                    .Take(8)
                    .OrderBy(m => m.CreatedAt)
                    .Select(m => new { m.Direction, m.Body })
                    .ToListAsync(ct);

                var system = BuildSystemPrompt(account, tenant);
                var result = await ai.CompleteAsync(system, context,
                    history.Select(h => (h.Direction == MessageDirection.Inbound ? "user" : "assistant", h.Body)).ToList(),
                    credentials, ct);

                if (result.Ok && !string.IsNullOrWhiteSpace(result.Reply))
                    return new BotReply(Truncate(result.Reply.Trim(), 3000), "ai", false, []);

                // The provider failed: hand off to a human when the business allows it.
                if (account.AiFallbackToHuman)
                    return new BotReply(account.FallbackMessage, "fallback", true, []);
            }
        }

        return new BotReply(account.FallbackMessage, "fallback", false, []);
    }

    public static string BuildSystemPrompt(WhatsAppAccount account, Tenant tenant)
    {
        var language = string.IsNullOrWhiteSpace(account.AiLanguage) ? "español" : account.AiLanguage!;
        var tone = string.IsNullOrWhiteSpace(account.AiTone) ? "cercano, claro y profesional" : account.AiTone!;
        var basePrompt = string.IsNullOrWhiteSpace(account.SystemPrompt)
            ? $"Eres el asistente virtual de {tenant.Name}. Responde en {language}, de forma breve y amable, con un tono {tone}."
            : account.SystemPrompt!;

        return basePrompt + $"""

            REGLAS OBLIGATORIAS:
            - Responde en {language} y en mensajes cortos (máximo 4 líneas).
            - Usa únicamente la información del CONTEXTO ACTUAL DEL NEGOCIO.
            - Nunca inventes precios, stock, horarios, envíos ni políticas.
            - Si no tienes el dato, dilo y ofrece pasar con un asesor humano.
            - No pidas datos sensibles ni prometas descuentos que no estén en el contexto.
            - Mantén un tono {tone}.
            """;
    }

    private async Task<List<BotProduct>> FindProductsAsync(string normalized, CancellationToken ct)
    {
        var tokens = normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(t => t.Length > 2 && !StopWords.Contains(t))
            .Distinct()
            .ToList();
        if (tokens.Count == 0) return [];

        var products = await db.Products
            .Include(p => p.Variants)
            .Where(p => p.IsActive)
            .ToListAsync(ct);

        var scored = products
            .Select(p =>
            {
                var target = Normalize($"{p.Name} {p.Brand} {p.Sku} {p.Tags} {p.CategoryId}");
                var score = tokens.Count(t => target.Contains(t, StringComparison.Ordinal));
                return (Product: p, Score: score);
            })
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Product.Name)
            .Take(4)
            .Select(x => new BotProduct(
                x.Product.Id,
                x.Product.Name,
                x.Product.Price,
                x.Product.Variants.Count > 0 ? x.Product.Variants.Sum(v => v.Stock) : x.Product.Stock,
                x.Product.ImageUrl,
                x.Product.Sku))
            .ToList();

        return scored;
    }

    private string BuildProductReply(WhatsAppAccount account, Tenant tenant, List<BotProduct> products, string normalized)
    {
        if (products.Count == 1)
        {
            var p = products[0];
            if (p.Stock <= 0)
                return $"Por ahora *{p.Name}* está agotado 😔. ¿Quieres que te avise cuando llegue o te muestro una alternativa?";
            return $"Sí, *{p.Name}* está disponible por *{Money(tenant, p.Price)}* y nos quedan {p.Stock} unidades. ¿Te gustaría reservarlo? 💜";
        }

        var lines = products.Select(p => p.Stock <= 0
            ? $"• {p.Name} — agotado"
            : $"• {p.Name} — {Money(tenant, p.Price)} ({p.Stock} disp.)");
        return "Claro, esto es lo que tenemos:\n" + string.Join('\n', lines) + "\n\n¿Cuál te interesa? Puedo ayudarte a reservarlo 😊";
    }

    private async Task<string> BuildAiContextAsync(WhatsAppAccount account, Tenant tenant, List<WhatsAppFaq> faqs, CancellationToken ct)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"NEGOCIO: {tenant.Name}. {tenant.Description}");
        sb.AppendLine($"Tipo: {tenant.BusinessType}. Moneda: {tenant.Currency} ({tenant.CurrencySymbol}). Impuesto: {tenant.TaxName} {tenant.TaxRate}%.");
        sb.AppendLine($"Dirección: {tenant.Address}, {tenant.City}. Teléfono: {tenant.Phone}. Web: {tenant.Website} Instagram: {tenant.Instagram}.");
        sb.AppendLine($"Horario: {account.BusinessHoursText ?? tenant.BusinessHours}");
        sb.AppendLine($"Medios de pago: {account.PaymentMethodsText ?? tenant.PaymentMethods}");
        if (!string.IsNullOrWhiteSpace(account.ServicesText)) sb.AppendLine($"Servicios: {account.ServicesText}");
        if (!string.IsNullOrWhiteSpace(account.LocationText)) sb.AppendLine($"Ubicación: {account.LocationText}");

        if (account.ProductLookupEnabled)
        {
            var products = await db.Products.Where(p => p.IsActive).OrderBy(p => p.Name).Take(40).ToListAsync(ct);
            sb.AppendLine("CATÁLOGO (nombre | precio | stock):");
            foreach (var p in products)
                sb.AppendLine($"- {p.Name} | {Money(tenant, p.Price)} | {(p.TrackStock ? p.Stock.ToString() : "servicio")}");
        }

        if (account.MenuEnabled)
        {
            var menuCategories = await db.MenuCategories.AsNoTracking()
                .Include(c => c.Items)
                .Where(c => c.IsActive)
                .OrderBy(c => c.Position).ThenBy(c => c.Name)
                .ToListAsync(ct);
            var withItems = menuCategories.Where(c => c.Items.Any(i => i.IsAvailable)).ToList();
            if (withItems.Count > 0)
            {
                sb.AppendLine("MENÚ (categoría | ítem | precio | descripción | etiquetas):");
                foreach (var category in withItems)
                {
                    foreach (var item in category.Items.Where(i => i.IsAvailable).OrderBy(i => i.Position).ThenBy(i => i.Name))
                    {
                        var description = string.IsNullOrWhiteSpace(item.Description) ? "" : item.Description!.Trim();
                        var tags = string.IsNullOrWhiteSpace(item.Tags) ? "" : $"[{item.Tags!.Trim()}]";
                        sb.AppendLine($"- {category.Name} | {item.Name} | {Money(tenant, item.Price)} | {description} {tags}".TrimEnd());
                    }
                }
            }
        }

        if (faqs.Count > 0)
        {
            sb.AppendLine("PREGUNTAS FRECUENTES:");
            foreach (var f in faqs.Take(30))
                sb.AppendLine($"- {f.Question}: {f.Answer}");
        }

        return sb.ToString();
    }

    private static bool ContainsMenuIntent(string normalized)
    {
        var tokens = normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        foreach (var keyword in MenuKeywords)
        {
            if (keyword.Contains(' '))
            {
                if (normalized.Contains(keyword, StringComparison.Ordinal)) return true;
            }
            else if (tokens.Contains(keyword))
            {
                return true;
            }
        }
        return false;
    }

    private string? ResolveMenuDocumentUrl(WhatsAppAccount account)
    {
        if (account.MenuPdfContent is { Length: > 0 } && !string.IsNullOrWhiteSpace(account.MenuPdfToken))
        {
            return !string.IsNullOrWhiteSpace(options.PublicUrl)
                ? $"{options.PublicUrl!.TrimEnd('/')}/api/public/menu/{account.MenuPdfToken}"
                : account.MenuPdfUrl;
        }
        return string.IsNullOrWhiteSpace(account.MenuPdfUrl) ? null : account.MenuPdfUrl;
    }

    private static string BuildMenuReply(Tenant tenant, List<MenuCategory> categories)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"*Menú de {tenant.Name}*");
        foreach (var category in categories)
        {
            var items = category.Items.Where(i => i.IsAvailable)
                .OrderBy(i => i.Position).ThenBy(i => i.Name).ToList();
            if (items.Count == 0) continue;
            sb.AppendLine();
            sb.AppendLine($"*{category.Name}*");
            foreach (var item in items)
            {
                var line = $"• {item.Name} — {Money(tenant, item.Price)}";
                if (!string.IsNullOrWhiteSpace(item.Description)) line += $" ({item.Description!.Trim()})";
                if (!string.IsNullOrWhiteSpace(item.Tags)) line += $" [{item.Tags!.Trim()}]";
                sb.AppendLine(line);
            }
        }
        var text = sb.ToString().Trim();
        return text.Length > 3500 ? text[..3500] + "\n…" : text;
    }

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max];

    private static bool ContainsAny(string source, IEnumerable<string> keywords) =>
        keywords.Any(k => source.Contains(k, StringComparison.Ordinal));
}

public sealed record AiCredentials(string? ApiKey, string BaseUrl, string Model, decimal Temperature, int MaxTokens);

public sealed record AiCompletionResult(bool Ok, string? Reply, string? Error);

/// <summary>OpenAI-compatible chat client. Each tenant can use its own key, base URL and model.</summary>
public sealed class AiChatClient(HttpClient http, WhatsAppOptions options)
{
    public AiCredentials Resolve(WhatsAppAccount account, SecretProtector protector)
    {
        var tenantKey = protector.Unprotect(account.AiApiKey);
        var key = string.IsNullOrWhiteSpace(tenantKey) ? options.AiApiKey : tenantKey;
        var baseUrl = string.IsNullOrWhiteSpace(account.AiBaseUrl) ? options.AiBaseUrl : account.AiBaseUrl!;
        return new AiCredentials(
            string.IsNullOrWhiteSpace(key) ? null : key.Trim(),
            baseUrl.TrimEnd('/'),
            string.IsNullOrWhiteSpace(account.AiModel) ? options.AiModel : account.AiModel!,
            account.AiTemperature,
            account.AiMaxTokens);
    }

    public string KeySource(WhatsAppAccount account, SecretProtector protector)
    {
        if (!string.IsNullOrWhiteSpace(protector.Unprotect(account.AiApiKey))) return "tenant";
        return string.IsNullOrWhiteSpace(options.AiApiKey) ? "none" : "server";
    }

    public async Task<AiCompletionResult> CompleteAsync(string system, string context,
        IReadOnlyList<(string Role, string Content)> messages, AiCredentials credentials, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(credentials.ApiKey))
            return new AiCompletionResult(false, null, "No hay una API key de IA configurada.");

        var payloadMessages = new List<object>
        {
            new { role = "system", content = system + "\n\nCONTEXTO ACTUAL DEL NEGOCIO:\n" + context }
        };
        payloadMessages.AddRange(messages.Select(m => new { role = m.Role, content = m.Content }));

        var payload = new
        {
            model = credentials.Model,
            temperature = (double)Math.Clamp(credentials.Temperature, 0m, 2m),
            max_tokens = Math.Clamp(credentials.MaxTokens, 50, 2000),
            messages = payloadMessages
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{credentials.BaseUrl}/chat/completions")
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", credentials.ApiKey);

        try
        {
            var response = await http.SendAsync(request, ct);
            var json = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
                return new AiCompletionResult(false, null, $"Proveedor IA {(int)response.StatusCode}: {Truncate(json, 300)}");

            using var doc = JsonDocument.Parse(json);
            var content = doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
            return string.IsNullOrWhiteSpace(content)
                ? new AiCompletionResult(false, null, "El proveedor de IA devolvió una respuesta vacía.")
                : new AiCompletionResult(true, content, null);
        }
        catch (Exception ex)
        {
            return new AiCompletionResult(false, null, ex.Message);
        }
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}

public sealed record MetaTestResult(bool Ok, string? DisplayPhoneNumber, string? VerifiedName,
    string? QualityRating, bool? WebhookSubscribed, string? Error);

public sealed record MetaActionResult(bool Ok, string? Error);

/// <summary>
/// Validates the tenant's Meta Cloud API credentials against Graph API and subscribes
/// the app to the WABA so webhook events start arriving automatically.
/// </summary>
public sealed class WhatsAppMetaClient(HttpClient http, SecretProtector protector, WhatsAppOptions options)
{
    public async Task<MetaTestResult> TestConnectionAsync(WhatsAppAccount account, CancellationToken ct = default)
    {
        var token = protector.Unprotect(account.AccessToken);
        if (string.IsNullOrWhiteSpace(account.PhoneNumberId))
            return new MetaTestResult(false, null, null, null, null, "Falta el Phone Number ID de Meta.");
        if (string.IsNullOrWhiteSpace(token))
            return new MetaTestResult(false, null, null, null, null, "Falta el Access Token de Meta.");

        try
        {
            var id = Uri.EscapeDataString(account.PhoneNumberId.Trim());
            using var request = new HttpRequestMessage(HttpMethod.Get,
                $"{options.GraphBaseUrl}/{id}?fields=display_phone_number,verified_name,quality_rating,platform_type");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await http.SendAsync(request, ct);
            var json = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
                return new MetaTestResult(false, null, null, null, null, ParseMetaError((int)response.StatusCode, json));

            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var display = root.TryGetProperty("display_phone_number", out var dp) ? dp.GetString() : null;
            var verifiedName = root.TryGetProperty("verified_name", out var vn) ? vn.GetString() : null;
            var quality = root.TryGetProperty("quality_rating", out var qr) ? qr.GetString() : null;

            bool? subscribed = null;
            if (!string.IsNullOrWhiteSpace(account.WabaId))
                subscribed = await IsWebhookSubscribedAsync(account.WabaId!, token, ct);

            return new MetaTestResult(true, display, verifiedName, quality, subscribed, null);
        }
        catch (Exception ex)
        {
            return new MetaTestResult(false, null, null, null, null, ex.Message);
        }
    }

    public async Task<MetaActionResult> SubscribeWebhookAsync(WhatsAppAccount account, CancellationToken ct = default)
    {
        var token = protector.Unprotect(account.AccessToken);
        if (string.IsNullOrWhiteSpace(account.WabaId))
            return new MetaActionResult(false, "Falta el WABA ID (WhatsApp Business Account ID) para suscribir el webhook.");
        if (string.IsNullOrWhiteSpace(token))
            return new MetaActionResult(false, "Falta el Access Token de Meta.");

        try
        {
            var wabaId = Uri.EscapeDataString(account.WabaId.Trim());
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{options.GraphBaseUrl}/{wabaId}/subscribed_apps");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await http.SendAsync(request, ct);
            var json = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
                return new MetaActionResult(false, ParseMetaError((int)response.StatusCode, json));
            return new MetaActionResult(true, null);
        }
        catch (Exception ex)
        {
            return new MetaActionResult(false, ex.Message);
        }
    }

    private async Task<bool?> IsWebhookSubscribedAsync(string wabaId, string token, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get,
                $"{options.GraphBaseUrl}/{Uri.EscapeDataString(wabaId.Trim())}/subscribed_apps");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) return null;
            var json = await response.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.TryGetProperty("data", out var data) &&
                   data.ValueKind == JsonValueKind.Array && data.GetArrayLength() > 0;
        }
        catch
        {
            return null;
        }
    }

    public static string ParseMetaError(int status, string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("error", out var err))
            {
                var message = err.TryGetProperty("message", out var m) ? m.GetString() : null;
                var code = err.TryGetProperty("code", out var c) && c.TryGetInt32(out var parsed) ? parsed : 0;
                var hint = code switch
                {
                    190 => "El Access Token no es válido o expiró. Genera un token permanente en Meta Business.",
                    100 => "El Phone Number ID o el WABA ID no son válidos. Verifícalos en Meta Developers.",
                    10 => "La app de Meta no tiene los permisos necesarios (whatsapp_business_messaging / whatsapp_business_management).",
                    80007 => "Se alcanzó el límite de llamadas a la API de Meta. Intenta de nuevo más tarde.",
                    _ => null
                };
                var text = $"Meta API {(status > 0 ? status : code)}: {message ?? "Error desconocido"}";
                return hint is null ? text : $"{text} — {hint}";
            }
        }
        catch
        {
            // Fall through to the raw payload below.
        }

        var raw = json.Length > 300 ? json[..300] : json;
        return $"Meta API {status}: {raw}";
    }
}
