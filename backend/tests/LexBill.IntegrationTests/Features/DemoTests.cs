using System.Net;
using System.Net.Http.Json;
using LexBill.Api.Features.Auth;
using LexBill.Api.Features.Contacts;
using LexBill.Api.Features.Demo;
using LexBill.Api.Features.FirmSettings;
using LexBill.Api.Persistence.Entities;
using LexBill.Api.Persistence.Seeding;
using LexBill.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace LexBill.IntegrationTests.Features;

[Collection(PostgresCollection.Name)]
public sealed class DemoTests(PostgresFixture postgres) : IAsyncLifetime
{
    private const string CronSecret = "test-demo-reset-cron-secret-2026";
    private LexBillWebAppFactory _factory = null!;
    private WebApplicationFactory<Program> _configuredFactory = null!;

    public async Task InitializeAsync()
    {
        _factory = new LexBillWebAppFactory(postgres.ConnectionString);
        await _factory.EnsureMigratedAsync();

        _configuredFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Demo:ResetSecret"] = CronSecret,
                    ["RateLimiting:DemoResetPermitLimit"] = "1",
                });
            });
        });
    }

    public async Task DisposeAsync()
    {
        await _configuredFactory.DisposeAsync();
        await _factory.DisposeAsync();
    }

    private HttpClient CreateConfiguredBrowserClient()
    {
        var client = _configuredFactory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("http://localhost"),
            HandleCookies = true,
            AllowAutoRedirect = false,
        });
        client.DefaultRequestHeaders.Add("Origin", LexBillWebAppFactory.TestOrigin);
        return client;
    }

    [Fact]
    public async Task Public_demo_summary_seeds_idempotently_and_exposes_working_public_invoice()
    {
        using var client = CreateConfiguredBrowserClient();

        // Ensure clean seed in this test factory's storage root
        using (var resetReq = new HttpRequestMessage(HttpMethod.Post, "/api/demo/reset"))
        {
            resetReq.Headers.Add(DemoEndpoints.DemoResetSecretHeader, CronSecret);
            var resetRes = await client.SendAsync(resetReq);
            Assert.Equal(HttpStatusCode.OK, resetRes.StatusCode);
        }

        var res1 = await client.GetAsync("/api/public/demo-summary");
        Assert.Equal(HttpStatusCode.OK, res1.StatusCode);
        var summary1 = await res1.Content.ReadFromJsonAsync<DemoSummaryResponse>();
        Assert.NotNull(summary1);
        Assert.Equal(DemoFirmSeeder.DemoFirmName, summary1.FirmName);
        Assert.Equal(3, summary1.AvailableRoles.Count);
        Assert.Contains(summary1.AvailableRoles, r => r.Role == "FirmAdmin");
        Assert.Contains(summary1.AvailableRoles, r => r.Role == "Attorney");
        Assert.Contains(summary1.AvailableRoles, r => r.Role == "Billing");
        Assert.True(summary1.Counts.Contacts >= 5);
        Assert.True(summary1.Counts.Leads >= 3);
        Assert.True(summary1.Counts.Matters >= 3);
        Assert.True(summary1.Counts.Invoices >= 4);
        Assert.True(summary1.Counts.Payments >= 2);
        Assert.False(string.IsNullOrWhiteSpace(summary1.SampleInvoicePublicToken));

        // Second call is idempotent (no duplicate rows)
        var res2 = await client.GetAsync("/api/public/demo-summary");
        Assert.Equal(HttpStatusCode.OK, res2.StatusCode);
        var summary2 = await res2.Content.ReadFromJsonAsync<DemoSummaryResponse>();
        Assert.NotNull(summary2);
        Assert.Equal(summary1.Counts, summary2.Counts);

        // Public invoice and PDF work for the seeded sample token
        var publicInvRes = await client.GetAsync($"/api/public/invoices/{summary1.SampleInvoicePublicToken}");
        Assert.Equal(HttpStatusCode.OK, publicInvRes.StatusCode);

        var publicPdfRes = await client.GetAsync($"/api/public/invoices/{summary1.SampleInvoicePublicToken}/pdf");
        Assert.Equal(HttpStatusCode.OK, publicPdfRes.StatusCode);
        Assert.Equal("application/pdf", publicPdfRes.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("FirmAdmin")]
    [InlineData("Attorney")]
    [InlineData("Billing")]
    public async Task Demo_login_signs_into_requested_role_and_sets_session_cookies(string role)
    {
        using var client = CreateConfiguredBrowserClient();

        var loginRes = await client.PostAsJsonAsync("/api/auth/demo-login", new DemoLoginRequest(role));
        Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);
        var auth = await loginRes.Content.ReadFromJsonAsync<AuthUserResponse>();
        Assert.NotNull(auth);
        Assert.Equal(role, auth.Role);
        Assert.True(auth.Firm.IsDemo);
        Assert.Equal(DemoFirmSeeder.DemoFirmName, auth.Firm.Name);

        var meRes = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, meRes.StatusCode);
        var me = await meRes.Content.ReadFromJsonAsync<AuthUserResponse>();
        Assert.NotNull(me);
        Assert.Equal(auth.Id, me.Id);
        Assert.Equal(role, me.Role);
    }

    [Fact]
    public async Task Demo_login_rejects_invalid_role_and_demo_firm_blocks_account_changes()
    {
        using var client = CreateConfiguredBrowserClient();

        var invalidRes = await client.PostAsJsonAsync("/api/auth/demo-login", new DemoLoginRequest("Staff"));
        Assert.Equal(HttpStatusCode.BadRequest, invalidRes.StatusCode);

        // Sign in as FirmAdmin and verify user creation is blocked with 403
        var loginRes = await client.PostAsJsonAsync("/api/auth/demo-login", new DemoLoginRequest("FirmAdmin"));
        Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);

        var createUserRes = await client.PostAsJsonAsync("/api/firm/users", new CreateFirmUserRequest(
            FullName: "Unauthorized New User",
            Email: "newuser@vanguardreyes.demo",
            Password: "Password123!",
            Role: "Staff"));
        Assert.Equal(HttpStatusCode.Forbidden, createUserRes.StatusCode);
    }

    [Fact]
    public async Task Demo_reset_restores_clean_seed_snapshot_and_enforces_rate_limit_with_cron_secret_bypass()
    {
        using var client = CreateConfiguredBrowserClient();

        var before = await client.GetFromJsonAsync<DemoSummaryResponse>("/api/public/demo-summary");
        Assert.NotNull(before);

        // Sign in as FirmAdmin and mutate demo data by adding a contact
        var loginRes = await client.PostAsJsonAsync("/api/auth/demo-login", new DemoLoginRequest("FirmAdmin"));
        Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);

        var createContactRes = await client.PostAsJsonAsync("/api/contacts", new UpsertContactRequest(
            Type: "Person",
            FirstName: "Temp",
            LastName: "Mutated",
            OrganizationName: null,
            Email: "temp@example.com",
            Phone: null,
            Address: null,
            Notes: null));
        Assert.Equal(HttpStatusCode.Created, createContactRes.StatusCode);

        var mutated = await client.GetFromJsonAsync<DemoSummaryResponse>("/api/public/demo-summary");
        Assert.NotNull(mutated);
        Assert.Equal(before.Counts.Contacts + 1, mutated.Counts.Contacts);

        // First anonymous reset succeeds
        var reset1 = await client.PostAsync("/api/demo/reset", content: null);
        Assert.Equal(HttpStatusCode.OK, reset1.StatusCode);
        var resetBody = await reset1.Content.ReadFromJsonAsync<DemoResetResponse>();
        Assert.NotNull(resetBody);
        Assert.Equal(DemoFirmSeeder.DemoFirmName, resetBody.FirmName);

        // Mutated contact is gone and counts are restored
        var after = await client.GetFromJsonAsync<DemoSummaryResponse>("/api/public/demo-summary");
        Assert.NotNull(after);
        Assert.Equal(before.Counts, after.Counts);

        // Immediate second anonymous reset without cron secret is rate-limited (429)
        var reset2 = await client.PostAsync("/api/demo/reset", content: null);
        Assert.Equal(HttpStatusCode.TooManyRequests, reset2.StatusCode);

        // Reset with valid X-Demo-Reset-Secret bypasses rate limit
        using var cronReq = new HttpRequestMessage(HttpMethod.Post, "/api/demo/reset");
        cronReq.Headers.Add(DemoEndpoints.DemoResetSecretHeader, CronSecret);
        var reset3 = await client.SendAsync(cronReq);
        Assert.Equal(HttpStatusCode.OK, reset3.StatusCode);
    }
}
