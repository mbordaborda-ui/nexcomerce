using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using NexComerce.Domain.WhatsApp;
using NexComerce.Infrastructure.WhatsApp;
using Xunit;

namespace NexComerce.IntegrationTests;

public sealed class WhatsAppMetaTests
{
    [Fact]
    public async Task Webhook_verification_returns_the_meta_challenge_for_the_tenant_token()
    {
        using var factory = new NexComerceApiFactory();
        using var client = factory.CreateApiClient();
        var auth = await RegisterAsync(client, "owner@meta-verify.com", "Meta Verify");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);

        var info = await client.GetFromJsonAsync<JsonElement>("/api/whatsapp/webhook-info");
        var token = info.GetProperty("verifyToken").GetString();
        Assert.False(string.IsNullOrWhiteSpace(token));

        var ok = await client.GetAsync(
            $"/api/webhooks/whatsapp?hub.mode=subscribe&hub.verify_token={Uri.EscapeDataString(token!)}&hub.challenge=challenge-123");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal("challenge-123", await ok.Content.ReadAsStringAsync());

        var wrong = await client.GetAsync(
            "/api/webhooks/whatsapp?hub.mode=subscribe&hub.verify_token=not-a-real-token&hub.challenge=challenge-123");
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
    }

    [Fact]
    public async Task Test_meta_endpoint_reports_missing_credentials_without_calling_meta()
    {
        using var factory = new NexComerceApiFactory();
        using var client = factory.CreateApiClient();
        var auth = await RegisterAsync(client, "owner@meta-missing.com", "Meta Missing");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);

        var test = await client.PostAsJsonAsync("/api/whatsapp/account/test-meta", new
        {
            phoneNumberId = (string?)null,
            accessToken = (string?)null,
            wabaId = (string?)null
        });
        Assert.Equal(HttpStatusCode.OK, test.StatusCode);
        var result = await test.Content.ReadFromJsonAsync<MetaResult>();
        Assert.NotNull(result);
        Assert.False(result!.Ok);
        Assert.Contains("Phone Number ID", result.Error);

        var subscribe = await client.PostAsJsonAsync("/api/whatsapp/account/subscribe-webhook", new
        {
            wabaId = (string?)null,
            accessToken = (string?)null
        });
        Assert.Equal(HttpStatusCode.OK, subscribe.StatusCode);
        var subResult = await subscribe.Content.ReadFromJsonAsync<MetaResult>();
        Assert.NotNull(subResult);
        Assert.False(subResult!.Ok);
        Assert.Contains("WABA ID", subResult.Error);
    }

    [Fact]
    public async Task Meta_client_validates_the_phone_and_detects_webhook_subscription()
    {
        var handler = new StubHandler(request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/subscribed_apps") && request.Method == HttpMethod.Get)
                return Json(HttpStatusCode.OK, """{"data":[{"id":"app-1"}]}""");
            if (path.EndsWith("/subscribed_apps") && request.Method == HttpMethod.Post)
                return Json(HttpStatusCode.OK, """{"success":true}""");
            return Json(HttpStatusCode.OK,
                """{"display_phone_number":"+57 300 111 2233","verified_name":"Tienda Demo","quality_rating":"GREEN"}""");
        });

        var client = new WhatsAppMetaClient(new HttpClient(handler), new SecretProtector("test-key"), new WhatsAppOptions());
        var account = new WhatsAppAccount
        {
            PhoneNumberId = "123456",
            WabaId = "654321",
            AccessToken = "EAAG-valid-token"
        };

        var result = await client.TestConnectionAsync(account);
        Assert.True(result.Ok);
        Assert.Equal("+57 300 111 2233", result.DisplayPhoneNumber);
        Assert.Equal("Tienda Demo", result.VerifiedName);
        Assert.Equal("GREEN", result.QualityRating);
        Assert.True(result.WebhookSubscribed);

        var subscribe = await client.SubscribeWebhookAsync(account);
        Assert.True(subscribe.Ok);
    }

    [Fact]
    public async Task Meta_client_translates_invalid_token_errors_into_actionable_messages()
    {
        var handler = new StubHandler(_ => Json(HttpStatusCode.Unauthorized,
            """{"error":{"message":"Invalid OAuth access token.","code":190}}"""));

        var client = new WhatsAppMetaClient(new HttpClient(handler), new SecretProtector("test-key"), new WhatsAppOptions());
        var account = new WhatsAppAccount
        {
            PhoneNumberId = "123456",
            WabaId = "654321",
            AccessToken = "expired-token"
        };

        var result = await client.TestConnectionAsync(account);
        Assert.False(result.Ok);
        Assert.Contains("Invalid OAuth access token", result.Error);
        Assert.Contains("Token", result.Error);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }

    private sealed record MetaResult(bool Ok, string? Error);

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

    private sealed record AuthPayload(string Token);
}
