using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using LexBill.Api.Features.Auth;
using LexBill.Api.Features.ClientPortal;
using LexBill.Api.Features.Contacts;
using LexBill.Api.Features.Invoices;
using LexBill.Api.Features.Matters;
using LexBill.Api.Features.Rates;
using LexBill.Api.Features.TimeEntries;
using LexBill.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace LexBill.IntegrationTests.Features;

[Collection(PostgresCollection.Name)]
public sealed class ClientPortalTests(PostgresFixture postgres) : IAsyncLifetime
{
    private LexBillWebAppFactory _factory = null!;

    public async Task InitializeAsync()
    {
        _factory = new LexBillWebAppFactory(postgres.ConnectionString);
        await _factory.EnsureMigratedAsync();
    }

    public Task DisposeAsync() => _factory.DisposeAsync().AsTask();

    [Fact]
    public async Task Public_invoice_lookup_and_pdf_succeed_without_authentication()
    {
        using var authClient = CreateBrowserClient(_factory);
        var firmName = $"Portal Test Law LLP {Guid.NewGuid():N}";
        await RegisterFirmAsync(authClient, firmName);

        var invoice = await CreateAndFinalizeInvoiceAsync(authClient, "portal-client@example.com");
        Assert.False(string.IsNullOrWhiteSpace(invoice.PublicToken));

        // Unauthenticated client with no cookies
        using var publicClient = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = false,
        });

        var getRes = await publicClient.GetAsync($"/api/public/invoices/{invoice.PublicToken}");
        Assert.Equal(HttpStatusCode.OK, getRes.StatusCode);
        Assert.True(getRes.Headers.TryGetValues("X-Robots-Tag", out var robotsValues));
        Assert.Contains("noindex, nofollow", robotsValues);

        var dto = (await getRes.Content.ReadFromJsonAsync<PublicInvoiceDto>())!;
        Assert.Equal(invoice.InvoiceNumber, dto.InvoiceNumber);
        Assert.Equal("Finalized", dto.Status);
        Assert.Equal(firmName, dto.Firm.Name);
        Assert.Equal("Acme Holdings", dto.Client.DisplayName);
        Assert.Equal("portal-client@example.com", dto.Client.Email);
        Assert.Single(dto.Lines);
        Assert.Equal(600m, dto.TotalAmount);
        Assert.Equal(600m, dto.BalanceDue);
        Assert.Equal("Wire to First Legal Bank, Acct #12345.", dto.PaymentInstructions);
        Assert.Equal($"/api/public/invoices/{invoice.PublicToken}/pdf", dto.PdfDownloadUrl);

        var pdfRes = await publicClient.GetAsync(dto.PdfDownloadUrl);
        Assert.Equal(HttpStatusCode.OK, pdfRes.StatusCode);
        Assert.Equal("application/pdf", pdfRes.Content.Headers.ContentType?.MediaType);
        Assert.True(pdfRes.Headers.TryGetValues("X-Robots-Tag", out var pdfRobotsValues));
        Assert.Contains("noindex, nofollow", pdfRobotsValues);

        var pdfBytes = await pdfRes.Content.ReadAsByteArrayAsync();
        Assert.True(pdfBytes.Length > 100);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfBytes, 0, 5));
    }

    [Fact]
    public async Task Invalid_public_token_returns_rfc7807_404_for_json_and_pdf()
    {
        using var publicClient = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = false,
        });

        var jsonRes = await publicClient.GetAsync("/api/public/invoices/nonexistent-token-12345");
        Assert.Equal(HttpStatusCode.NotFound, jsonRes.StatusCode);
        Assert.Equal("application/problem+json", jsonRes.Content.Headers.ContentType?.MediaType);

        using var doc = JsonDocument.Parse(await jsonRes.Content.ReadAsStringAsync());
        Assert.Equal(404, doc.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("invoice.not_found", doc.RootElement.GetProperty("code").GetString());

        var pdfRes = await publicClient.GetAsync("/api/public/invoices/nonexistent-token-12345/pdf");
        Assert.Equal(HttpStatusCode.NotFound, pdfRes.StatusCode);
        Assert.Equal("application/problem+json", pdfRes.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Public_invoice_endpoints_are_rate_limited()
    {
        using var limitedFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["RateLimiting:PublicInvoicePermitLimit"] = "2",
                });
            });
        });

        using var publicClient = limitedFactory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = false,
        });

        var res1 = await publicClient.GetAsync("/api/public/invoices/rate-limit-probe");
        var res2 = await publicClient.GetAsync("/api/public/invoices/rate-limit-probe");
        var res3 = await publicClient.GetAsync("/api/public/invoices/rate-limit-probe");

        Assert.Equal(HttpStatusCode.NotFound, res1.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, res2.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, res3.StatusCode);
        Assert.Equal("application/problem+json", res3.Content.Headers.ContentType?.MediaType);
    }

    private static HttpClient CreateBrowserClient(WebApplicationFactory<Program> factory)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true,
        });
        client.DefaultRequestHeaders.Add("Origin", "http://localhost");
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
            DueDate: new DateOnly(2027, 1, 19),
            PaymentInstructions: "Wire to First Legal Bank, Acct #12345."));
        draftRes.EnsureSuccessStatusCode();
        var draft = (await draftRes.Content.ReadFromJsonAsync<InvoiceDetailDto>())!;

        var finRes = await client.PostAsync($"/api/invoices/{draft.Id}/finalize", null);
        finRes.EnsureSuccessStatusCode();
        return (await finRes.Content.ReadFromJsonAsync<InvoiceDetailDto>())!;
    }
}
