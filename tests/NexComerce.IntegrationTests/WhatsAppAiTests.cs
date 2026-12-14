using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NexComerce.Domain.Common;
using NexComerce.Domain.WhatsApp;
using NexComerce.Infrastructure.Persistence;
using Xunit;

namespace NexComerce.IntegrationTests;

public sealed class WhatsAppAiTests
{
    [Fact]
    public async Task Opt_out_stops_automated_replies_and_blocks_the_contact()
    {
        using var factory = new NexComerceApiFactory();
        using var client = factory.CreateApiClient();
        await SeedAccountAsync(factory, client, "pn-optout");

        var first = await PostWebhookAsync(client, "pn-optout", "573001112233", "BAJA", "wamid.optout.1");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        using (var scope = factory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.TenantBypass = true;
            var contact = await db.WhatsAppContacts.FirstAsync(c => c.WaId == "573001112233");
            Assert.NotNull(contact.OptedOutAt);
            Assert.True(contact.IsBlocked);
            Assert.Equal(1, await db.Messages.CountAsync(m => m.Direction == MessageDirection.Outbound));
        }

        // Any later message is stored but never answered automatically.
        await PostWebhookAsync(client, "pn-optout", "573001112233", "Hola, ¿tienen stock?", "wamid.optout.2");

        using (var scope = factory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.TenantBypass = true;
            Assert.Equal(1, await db.Messages.CountAsync(m => m.Direction == MessageDirection.Outbound));
        }
    }

    [Fact]
    public async Task Repeated_webhook_message_id_is_processed_only_once()
    {
        using var factory = new NexComerceApiFactory();
        using var client = factory.CreateApiClient();
        await SeedAccountAsync(factory, client, "pn-dedup");

        await PostWebhookAsync(client, "pn-dedup", "573001112244", "Hola", "wamid.dup.1");
        await PostWebhookAsync(client, "pn-dedup", "573001112244", "Hola", "wamid.dup.1");

        using var scope = factory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.TenantBypass = true;
        Assert.Equal(1, await db.Messages.CountAsync(m => m.ExternalId == "wamid.dup.1"));
        Assert.Equal(1, await db.Messages.CountAsync(m => m.Direction == MessageDirection.Outbound));
    }

    [Fact]
    public async Task Delivery_status_callback_updates_the_outbound_message()
    {
        using var factory = new NexComerceApiFactory();
        using var client = factory.CreateApiClient();
        var tenantId = await SeedAccountAsync(factory, client, "pn-status");

        using (var scope = factory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.TenantBypass = true;
            var contact = new WhatsAppContact { TenantId = tenantId, WaId = "573001112255", Name = "Cliente" };
            db.WhatsAppContacts.Add(contact);
            var conversation = new Conversation { TenantId = tenantId, ContactId = contact.Id };
            db.Conversations.Add(conversation);
            db.Messages.Add(new Message
            {
                TenantId = tenantId,
                ConversationId = conversation.Id,
                Direction = MessageDirection.Outbound,
                Body = "Hola",
                ExternalId = "wamid.status.1",
                Status = "sent"
            });
            await db.SaveChangesAsync();
        }

        var response = await client.PostAsJsonAsync("/api/webhooks/whatsapp", new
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
                                metadata = new { phone_number_id = "pn-status" },
                                statuses = new[] { new { id = "wamid.status.1", status = "read" } }
                            }
                        }
                    }
                }
            }
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var verifyScope = factory.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        verifyDb.TenantBypass = true;
        var message = await verifyDb.Messages.FirstAsync(m => m.ExternalId == "wamid.status.1");
        Assert.Equal("read", message.Status);
        Assert.NotNull(message.StatusUpdatedAt);
    }

    [Fact]
    public async Task Ai_key_is_stored_encrypted_and_reported_as_tenant_owned()
    {
        using var factory = new NexComerceApiFactory();
        using var client = factory.CreateApiClient();
        var auth = await RegisterAsync(client, "owner@ai-config.com", "IA Config");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);

        var save = await client.PutAsJsonAsync("/api/whatsapp/account", new
        {
            isEnabled = false,
            aiEnabled = true,
            welcomeMessage = "Hola",
            fallbackMessage = "Un asesor te ayuda",
            handoffMessage = "Te paso con un asesor",
            aiApiKey = "sk-test-tenant-secret",
            aiProvider = "openai",
            aiBaseUrl = "https://api.openai.com/v1",
            aiTemperature = 0.4m,
            aiMaxTokens = 400,
            aiLanguage = "es",
            aiTone = "cercano",
            aiFallbackToHuman = true,
            respect24HourWindow = true,
            automatedRepliesPerHour = 20,
            optOutKeywords = "baja,stop",
            handoffKeywords = "asesor,humano",
            optOutMessage = "Listo, no más mensajes."
        });
        Assert.Equal(HttpStatusCode.OK, save.StatusCode);

        using (var scope = factory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.TenantBypass = true;
            var account = await db.WhatsAppAccounts.FirstAsync(a => a.TenantId == auth.Tenant.Id);
            Assert.NotNull(account.AiApiKey);
            Assert.StartsWith("enc:", account.AiApiKey);
            Assert.DoesNotContain("sk-test-tenant-secret", account.AiApiKey);
            Assert.Equal(400, account.AiMaxTokens);
        }

        var accountResponse = await client.GetAsync("/api/whatsapp/account");
        accountResponse.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await accountResponse.Content.ReadAsStringAsync());
        Assert.True(json.RootElement.GetProperty("hasTenantAiKey").GetBoolean());
        Assert.Equal("tenant", json.RootElement.GetProperty("aiKeySource").GetString());
        Assert.Equal(20, json.RootElement.GetProperty("automatedRepliesPerHour").GetInt32());
    }

    private static async Task<Guid> SeedAccountAsync(NexComerceApiFactory factory, HttpClient client, string phoneNumberId)
    {
        var auth = await RegisterAsync(client, $"owner-{phoneNumberId}@whatsapp.test", "WhatsApp Test");
        using var scope = factory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.TenantBypass = true;
        db.WhatsAppAccounts.Add(new WhatsAppAccount
        {
            TenantId = auth.Tenant.Id,
            PhoneNumberId = phoneNumberId,
            DisplayPhoneNumber = "+57 300 000 0000",
            IsEnabled = true,
            AutoReplyEnabled = true,
            AiEnabled = false,
            WelcomeMessage = "¡Hola! ¿En qué te ayudamos?",
            FallbackMessage = "Un asesor te ayudará pronto.",
            HandoffMessage = "Te paso con un asesor.",
            OptOutKeywords = "baja,stop",
            OptOutMessage = "Listo, no enviaremos más mensajes automáticos.",
            AutomatedRepliesPerHour = 25
        });
        await db.SaveChangesAsync();
        return auth.Tenant.Id;
    }

    private static async Task<HttpResponseMessage> PostWebhookAsync(HttpClient client, string phoneNumberId,
        string from, string body, string externalId) =>
        await client.PostAsJsonAsync("/api/webhooks/whatsapp", new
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
                                metadata = new { phone_number_id = phoneNumberId },
                                contacts = new[] { new { profile = new { name = "Cliente Test" } } },
                                messages = new[]
                                {
                                    new
                                    {
                                        from,
                                        id = externalId,
                                        type = "text",
                                        text = new { body }
                                    }
                                }
                            }
                        }
                    }
                }
            }
        });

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
