using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NexComerce.Domain.Common;
using NexComerce.Domain.WhatsApp;
using NexComerce.Infrastructure.Persistence;
using Xunit;

namespace NexComerce.IntegrationTests;

public sealed class WhatsAppMenuTests
{
    [Fact]
    public async Task Menu_items_are_listed_by_the_chatbot_and_omit_unavailable_dishes()
    {
        using var factory = new NexComerceApiFactory();
        using var client = factory.CreateApiClient();
        var auth = await RegisterAsync(client, "owner@menu-text.com", "Restaurante Menú");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);

        var category = await CreateCategoryAsync(client, "Platos fuertes", 0);
        var bandeja = await CreateItemAsync(client, category, "Bandeja paisa", 28000m, available: true, "Frijoles, arroz y chicharrón");
        await CreateItemAsync(client, category, "Sopa del día", 12000m, available: false, null);

        var menu = await client.GetFromJsonAsync<JsonElement>("/api/whatsapp/menu");
        Assert.Equal(1, menu.GetProperty("categories").GetArrayLength());
        Assert.Equal(2, menu.GetProperty("categories")[0].GetProperty("items").GetArrayLength());

        var simulate = await client.PostAsJsonAsync("/api/whatsapp/simulate", new { message = "Muéstrame el menú, por favor" });
        Assert.Equal(HttpStatusCode.OK, simulate.StatusCode);
        using var reply = JsonDocument.Parse(await simulate.Content.ReadAsStringAsync());
        Assert.Equal("menu", reply.RootElement.GetProperty("intent").GetString());
        var text = reply.RootElement.GetProperty("reply").GetString() ?? string.Empty;
        Assert.Contains("Platos fuertes", text);
        Assert.Contains("Bandeja paisa", text);
        Assert.Contains("28,000.00", text);
        Assert.DoesNotContain("Sopa del día", text);

        // Another tenant never sees this menu.
        using var otherClient = factory.CreateApiClient();
        var other = await RegisterAsync(otherClient, "owner@menu-other.com", "Otro Negocio");
        otherClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", other.Token);
        var otherMenu = await otherClient.GetFromJsonAsync<JsonElement>("/api/whatsapp/menu");
        Assert.Equal(0, otherMenu.GetProperty("categories").GetArrayLength());
        var otherSimulate = await otherClient.PostAsJsonAsync("/api/whatsapp/simulate", new { message = "Muéstrame el menú" });
        using var otherReply = JsonDocument.Parse(await otherSimulate.Content.ReadAsStringAsync());
        Assert.DoesNotContain(bandeja.ToString(), otherReply.RootElement.GetProperty("reply").GetString() ?? string.Empty);
    }

    [Fact]
    public async Task Uploaded_menu_pdf_is_public_and_sent_as_a_document_when_asked()
    {
        using var factory = new NexComerceApiFactory();
        using var client = factory.CreateApiClient();
        var auth = await RegisterAsync(client, "owner@menu-pdf.com", "Restaurante PDF");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);

        var pdfBytes = Encoding.UTF8.GetBytes("%PDF-1.4\n1 0 obj\n<< /Type /Catalog >>\nendobj\n%%EOF");
        var upload = await client.PostAsJsonAsync("/api/whatsapp/menu/pdf", new
        {
            fileName = "carta.pdf",
            contentBase64 = Convert.ToBase64String(pdfBytes)
        });
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        using var uploaded = JsonDocument.Parse(await upload.Content.ReadAsStringAsync());
        var pdfUrl = uploaded.RootElement.GetProperty("pdfUrl").GetString();
        Assert.Equal("uploaded", uploaded.RootElement.GetProperty("pdfMode").GetString());
        Assert.Equal("carta.pdf", uploaded.RootElement.GetProperty("pdfFileName").GetString());
        Assert.NotNull(pdfUrl);

        // Meta (or anyone with the unguessable token) can download the PDF.
        var path = new Uri(pdfUrl!).AbsolutePath;
        var download = await factory.CreateApiClient().GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("application/pdf", download.Content.Headers.ContentType?.MediaType);
        Assert.Equal(pdfBytes, await download.Content.ReadAsByteArrayAsync());

        // Invalid files are rejected.
        var invalid = await client.PostAsJsonAsync("/api/whatsapp/menu/pdf", new
        {
            fileName = "nota.txt",
            contentBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes("hola mundo"))
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        var settings = await client.PutAsJsonAsync("/api/whatsapp/menu/settings", new
        {
            menuEnabled = true,
            sendMenuPdf = true,
            menuPdfCaption = "Este es nuestro menú 📋"
        });
        Assert.Equal(HttpStatusCode.OK, settings.StatusCode);

        var simulate = await client.PostAsJsonAsync("/api/whatsapp/simulate", new { message = "¿Me pasas la carta?" });
        using var reply = JsonDocument.Parse(await simulate.Content.ReadAsStringAsync());
        Assert.Equal("menu_pdf", reply.RootElement.GetProperty("intent").GetString());
        Assert.Equal(pdfUrl, reply.RootElement.GetProperty("documentUrl").GetString());
        Assert.Equal("carta.pdf", reply.RootElement.GetProperty("documentFileName").GetString());
        Assert.Equal("Este es nuestro menú 📋", reply.RootElement.GetProperty("reply").GetString());

        // Prepare the WhatsApp account so an inbound webhook produces a stored document message.
        var saveAccount = await client.PutAsJsonAsync("/api/whatsapp/account", new
        {
            phoneNumberId = "pn-menu-pdf",
            isEnabled = true,
            autoReplyEnabled = true,
            productLookupEnabled = false,
            aiEnabled = false,
            respect24HourWindow = true,
            automatedRepliesPerHour = 25,
            welcomeMessage = "Hola",
            fallbackMessage = "Un asesor te ayuda",
            handoffMessage = "Te paso con un asesor"
        });
        Assert.Equal(HttpStatusCode.OK, saveAccount.StatusCode);

        var webhook = await client.PostAsJsonAsync("/api/webhooks/whatsapp", new
        {
            entry = new[]
            {
                new
                {
                    changes = new[]
                    {
                        new
                        {
                            value = new
                            {
                                metadata = new { phone_number_id = "pn-menu-pdf" },
                                contacts = new[] { new { profile = new { name = "Cliente Menú" } } },
                                messages = new[]
                                {
                                    new
                                    {
                                        from = "573001119999",
                                        id = "wamid.menu.1",
                                        type = "text",
                                        text = new { body = "Hola, me pasas el menú?" }
                                    }
                                }
                            }
                        }
                    }
                }
            }
        });
        Assert.Equal(HttpStatusCode.OK, webhook.StatusCode);

        using var scope = factory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.TenantBypass = true;
        var outbound = await db.Messages
            .Where(m => m.TenantId == auth.Tenant.Id && m.Direction == MessageDirection.Outbound)
            .SingleAsync();
        Assert.Equal("menu_pdf", outbound.Intent);
        Assert.Equal("document", outbound.Type);
        Assert.Equal(pdfUrl, outbound.MediaUrl);
    }

    private static async Task<Guid> CreateCategoryAsync(HttpClient client, string name, int position)
    {
        var response = await client.PostAsJsonAsync("/api/whatsapp/menu/categories", new
        {
            name,
            description = (string?)null,
            position,
            isActive = true
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return payload.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<Guid> CreateItemAsync(HttpClient client, Guid categoryId, string name, decimal price,
        bool available, string? description)
    {
        var response = await client.PostAsJsonAsync("/api/whatsapp/menu/items", new
        {
            categoryId,
            name,
            description,
            price,
            isAvailable = available,
            position = 0,
            tags = (string?)null
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return payload.RootElement.GetProperty("id").GetGuid();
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
}
