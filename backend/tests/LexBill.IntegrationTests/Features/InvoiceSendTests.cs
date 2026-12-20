using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using LexBill.Api.Common.Email;
using LexBill.Api.Features.Auth;
using LexBill.Api.Features.Contacts;
using LexBill.Api.Features.Demo;
using LexBill.Api.Features.Invoices;
using LexBill.Api.Features.Matters;
using LexBill.Api.Features.Rates;
using LexBill.Api.Features.TimeEntries;
using LexBill.Api.Persistence;
using LexBill.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LexBill.IntegrationTests.Features;

[Collection(PostgresCollection.Name)]
public sealed class InvoiceSendTests(PostgresFixture postgres) : IAsyncLifetime
{
    private LexBillWebAppFactory _factory = null!;

    public async Task InitializeAsync()
    {
        _factory = new LexBillWebAppFactory(postgres.ConnectionString);
        await _factory.EnsureMigratedAsync();
    }

    public Task DisposeAsync() => _factory.DisposeAsync().AsTask();

    [Fact]
    public async Task Demo_firm_send_persists_to_DemoEmailMessages_without_external_network_call_and_transitions_Finalized_to_Sent()
    {
        var externalCallCount = 0;
        var handler = new CapturingHttpMessageHandler(_ =>
        {
            Interlocked.Increment(ref externalCallCount);
            throw new InvalidOperationException("External network call should never happen for demo firms.");
        });

        using var demoFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Email:Provider"] = "Resend",
                    ["Email:Resend:ApiKey"] = "re_test_demo_should_not_be_used",
                    ["Email:PublicBaseUrl"] = "https://lexbill.test",
                });
            });
            builder.ConfigureServices(services =>
            {
                services.AddHttpClient<ResendEmailSender>()
                    .ConfigurePrimaryHttpMessageHandler(() => handler);
            });
        });

        using var client = CreateBrowserClient(demoFactory);
        var demoFirmName = $"Demo Sandbox LLP {Guid.NewGuid():N}";
        await RegisterFirmAsync(client, demoFirmName);

        // Mark firm as demo
        using (var scope = demoFactory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var firm = await db.Firms.SingleAsync(f => f.Name == demoFirmName);
            firm.IsDemo = true;
            await db.SaveChangesAsync();
        }

        var invoice = await CreateAndFinalizeInvoiceAsync(client, "demo-client@example.com");
        Assert.Equal("Finalized", invoice.Status);
        Assert.Null(invoice.SentAt);

        var sendRes = await client.PostAsJsonAsync(
            $"/api/invoices/{invoice.Id}/send",
            new SendInvoiceRequest(Message: "Thank you for your business."));
        Assert.Equal(HttpStatusCode.OK, sendRes.StatusCode);

        var sendPayload = (await sendRes.Content.ReadFromJsonAsync<SendInvoiceResponse>())!;
        Assert.Equal("DemoOutbox", sendPayload.DeliveryProvider);
        Assert.Equal("demo-client@example.com", sendPayload.RecipientEmail);
        Assert.NotNull(sendPayload.DemoMessageId);
        Assert.Null(sendPayload.ExternalMessageId);
        Assert.Equal("Sent", sendPayload.Invoice.Status);
        Assert.NotNull(sendPayload.Invoice.SentAt);
        Assert.Equal(0, externalCallCount);

        // Verify Demo Outbox endpoints return the persisted email
        var listRes = await client.GetAsync("/api/demo/outbox");
        Assert.Equal(HttpStatusCode.OK, listRes.StatusCode);
        var list = (await listRes.Content.ReadFromJsonAsync<List<DemoEmailListItemDto>>())!;
        Assert.Single(list);
        Assert.Equal(sendPayload.DemoMessageId, list[0].Id);
        Assert.Equal(invoice.Id, list[0].InvoiceId);

        var detailRes = await client.GetAsync($"/api/demo/outbox/{sendPayload.DemoMessageId}");
        Assert.Equal(HttpStatusCode.OK, detailRes.StatusCode);
        var detail = (await detailRes.Content.ReadFromJsonAsync<DemoEmailDetailDto>())!;
        Assert.Contains(invoice.InvoiceNumber!, detail.Subject);
        Assert.Contains($"https://lexbill.test/i/{invoice.PublicToken}", detail.HtmlBody);
        Assert.Contains($"https://lexbill.test/api/public/invoices/{invoice.PublicToken}/pdf", detail.HtmlBody);
        Assert.Contains("Thank you for your business.", detail.HtmlBody);
        Assert.NotNull(detail.TextBody);
        Assert.Contains($"https://lexbill.test/i/{invoice.PublicToken}", detail.TextBody!);
    }

    [Fact]
    public async Task Real_firm_send_dispatches_via_Resend_http_api_and_transitions_Finalized_to_Sent()
    {
        HttpRequestMessage? capturedRequest = null;
        string? capturedBody = null;

        var handler = new CapturingHttpMessageHandler(async req =>
        {
            capturedRequest = req;
            capturedBody = req.Content is null ? null : await req.Content.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"id":"re_msg_98765"}""", Encoding.UTF8, "application/json"),
            };
        });

        using var resendFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Email:Provider"] = "Resend",
                    ["Email:FromEmail"] = "billing@realfirm.test",
                    ["Email:FromName"] = "Real Firm Billing",
                    ["Email:PublicBaseUrl"] = "https://app.realfirm.test",
                    ["Email:Resend:ApiKey"] = "re_live_test_key_123",
                    ["Email:Resend:BaseUrl"] = "https://api.resend.com",
                });
            });
            builder.ConfigureServices(services =>
            {
                services.AddHttpClient<ResendEmailSender>()
                    .ConfigurePrimaryHttpMessageHandler(() => handler);
            });
        });

        using var client = CreateBrowserClient(resendFactory);
        await RegisterFirmAsync(client, "Real Firm LLP");

        var invoice = await CreateAndFinalizeInvoiceAsync(client, "billing@acmecorp.test");

        var sendRes = await client.PostAsJsonAsync($"/api/invoices/{invoice.Id}/send", new SendInvoiceRequest());
        Assert.Equal(HttpStatusCode.OK, sendRes.StatusCode);

        var sendPayload = (await sendRes.Content.ReadFromJsonAsync<SendInvoiceResponse>())!;
        Assert.Equal("Resend", sendPayload.DeliveryProvider);
        Assert.Equal("re_msg_98765", sendPayload.ExternalMessageId);
        Assert.Null(sendPayload.DemoMessageId);
        Assert.Equal("Sent", sendPayload.Invoice.Status);
        Assert.NotNull(sendPayload.Invoice.SentAt);

        Assert.NotNull(capturedRequest);
        Assert.Equal(HttpMethod.Post, capturedRequest!.Method);
        Assert.Equal("https://api.resend.com/emails", capturedRequest.RequestUri?.ToString());
        Assert.Equal("Bearer", capturedRequest.Headers.Authorization?.Scheme);
        Assert.Equal("re_live_test_key_123", capturedRequest.Headers.Authorization?.Parameter);

        Assert.NotNull(capturedBody);
        using var json = JsonDocument.Parse(capturedBody!);
        Assert.Equal("billing@acmecorp.test", json.RootElement.GetProperty("to")[0].GetString());
        Assert.Contains(invoice.InvoiceNumber!, json.RootElement.GetProperty("subject").GetString()!);
        Assert.Contains($"https://app.realfirm.test/i/{invoice.PublicToken}", json.RootElement.GetProperty("html").GetString()!);

        // Non-demo firms cannot access Demo Outbox
        var outboxRes = await client.GetAsync("/api/demo/outbox");
        Assert.Equal(HttpStatusCode.NotFound, outboxRes.StatusCode);
    }

    [Fact]
    public async Task Send_rejects_draft_and_void_invoices_with_409_and_missing_email_with_400()
    {
        using var client = _factory.CreateBrowserClient();
        await RegisterFirmAsync(client, "Validation Firm LLP");

        var matter = await CreateMatterAsync(client, "No-Email Matter", clientEmail: null);
        await CreateFirmRateCardAsync(client, 250m);
        var te = await CreateTimeEntryAsync(client, matter.Id, 1.0m, "Initial review");

        var draftRes = await client.PostAsJsonAsync("/api/invoices", new CreateDraftInvoiceRequest(
            MatterId: matter.Id,
            TimeEntryIds: [te.Id]));
        draftRes.EnsureSuccessStatusCode();
        var draft = (await draftRes.Content.ReadFromJsonAsync<InvoiceDetailDto>())!;

        // Draft cannot be sent
        var sendDraftRes = await client.PostAsJsonAsync($"/api/invoices/{draft.Id}/send", new SendInvoiceRequest(ToEmail: "a@b.com"));
        Assert.Equal(HttpStatusCode.Conflict, sendDraftRes.StatusCode);

        // Finalize
        var finRes = await client.PostAsync($"/api/invoices/{draft.Id}/finalize", null);
        finRes.EnsureSuccessStatusCode();

        // Missing email -> 400
        var sendMissingEmailRes = await client.PostAsJsonAsync($"/api/invoices/{draft.Id}/send", new SendInvoiceRequest());
        Assert.Equal(HttpStatusCode.BadRequest, sendMissingEmailRes.StatusCode);

        // Void -> 409 on send
        var voidRes = await client.PostAsJsonAsync($"/api/invoices/{draft.Id}/void", new VoidInvoiceRequest("Cancelled"));
        voidRes.EnsureSuccessStatusCode();

        var sendVoidRes = await client.PostAsJsonAsync($"/api/invoices/{draft.Id}/send", new SendInvoiceRequest(ToEmail: "a@b.com"));
        Assert.Equal(HttpStatusCode.Conflict, sendVoidRes.StatusCode);
    }

    private static HttpClient CreateBrowserClient(WebApplicationFactory<Program> factory)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("http://localhost"),
            HandleCookies = true,
            AllowAutoRedirect = false,
        });
        client.DefaultRequestHeaders.Add("Origin", LexBillWebAppFactory.TestOrigin);
        return client;
    }

    private static async Task<AuthUserResponse> RegisterFirmAsync(HttpClient client, string firmName)
    {
        var unique = Guid.NewGuid().ToString("N")[..8];
        var res = await client.PostAsJsonAsync("/api/auth/register-firm", new RegisterFirmRequest(
            FirmName: firmName,
            FullName: "Admin User",
            Email: $"admin-{unique}@example.com",
            Password: "Password123"));
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<AuthUserResponse>())!;
    }

    private static async Task<MatterDetailDto> CreateMatterAsync(HttpClient client, string title, string? clientEmail)
    {
        var contactRes = await client.PostAsJsonAsync("/api/contacts", new UpsertContactRequest(
            "Organization",
            null,
            null,
            "Acme Holdings",
            clientEmail,
            null,
            "123 Client Way",
            null));
        contactRes.EnsureSuccessStatusCode();
        var contact = (await contactRes.Content.ReadFromJsonAsync<ContactDto>())!;

        var matterRes = await client.PostAsJsonAsync("/api/matters", new UpsertMatterRequest(
            title,
            null,
            contact.Id,
            null,
            null,
            "Open",
            "Hourly",
            null,
            null,
            new DateOnly(2026, 1, 1),
            null));
        matterRes.EnsureSuccessStatusCode();
        return (await matterRes.Content.ReadFromJsonAsync<MatterDetailDto>())!;
    }

    private static async Task CreateFirmRateCardAsync(HttpClient client, decimal rate)
    {
        var res = await client.PostAsJsonAsync("/api/rates", new UpsertRateCardRequest(
            MatterId: null,
            UserId: null,
            HourlyRate: rate,
            EffectiveFrom: new DateOnly(2026, 1, 1),
            EffectiveTo: null,
            Notes: null));
        res.EnsureSuccessStatusCode();
    }

    private static async Task<TimeEntryDto> CreateTimeEntryAsync(HttpClient client, Guid matterId, decimal hours, string description)
    {
        var res = await client.PostAsJsonAsync("/api/time-entries", new CreateTimeEntryRequest(
            matterId,
            null,
            new DateOnly(2026, 12, 20),
            hours,
            description,
            true));
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<TimeEntryDto>())!;
    }

    private static async Task<InvoiceDetailDto> CreateAndFinalizeInvoiceAsync(HttpClient client, string clientEmail)
    {
        var matter = await CreateMatterAsync(client, "General Counsel Retainer", clientEmail);
        await CreateFirmRateCardAsync(client, 300m);
        var te = await CreateTimeEntryAsync(client, matter.Id, 2.0m, "Contract review");

        var draftRes = await client.PostAsJsonAsync("/api/invoices", new CreateDraftInvoiceRequest(
            MatterId: matter.Id,
            TimeEntryIds: [te.Id],
            IssueDate: new DateOnly(2026, 12, 20),
            DueDate: new DateOnly(2027, 1, 19)));
        draftRes.EnsureSuccessStatusCode();
        var draft = (await draftRes.Content.ReadFromJsonAsync<InvoiceDetailDto>())!;

        var finRes = await client.PostAsync($"/api/invoices/{draft.Id}/finalize", null);
        finRes.EnsureSuccessStatusCode();
        return (await finRes.Content.ReadFromJsonAsync<InvoiceDetailDto>())!;
    }

    private sealed class CapturingHttpMessageHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            handler(request);
    }
}
