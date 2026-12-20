using System.Net;
using System.Net.Http.Json;
using LexBill.Api.Features.Auth;
using LexBill.Api.Features.Contacts;
using LexBill.Api.Features.Matters;
using LexBill.Api.Features.Rates;
using LexBill.IntegrationTests.Infrastructure;

namespace LexBill.IntegrationTests.Features;

[Collection(PostgresCollection.Name)]
public sealed class RatesTests(PostgresFixture postgres) : IAsyncLifetime
{
    private LexBillWebAppFactory _factory = null!;

    public async Task InitializeAsync()
    {
        _factory = new LexBillWebAppFactory(postgres.ConnectionString);
        await _factory.EnsureMigratedAsync();
    }

    public Task DisposeAsync() => _factory.DisposeAsync().AsTask();

    [Fact]
    public async Task Rate_card_crud_and_four_level_effective_rate_resolution_work()
    {
        using var client = _factory.CreateBrowserClient();
        var admin = await RegisterFirmAsync(client, "Rates Alpha LLP");
        var matter = await CreateMatterAsync(client, "Corporate Retainer");

        // No rate cards yet -> effective rate returns 422 UnprocessableEntity
        var missingRes = await client.GetAsync($"/api/rates/effective?matterId={matter.Id}&userId={admin.Id}&asOf=2026-12-20");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, missingRes.StatusCode);

        // 1. Firm default ($250/hr)
        var firmRateRes = await client.PostAsJsonAsync("/api/rates", new UpsertRateCardRequest(
            MatterId: null,
            UserId: null,
            HourlyRate: 250m,
            EffectiveFrom: new DateOnly(2026, 1, 1),
            EffectiveTo: null,
            Notes: "Standard firm rate"));
        Assert.Equal(HttpStatusCode.Created, firmRateRes.StatusCode);
        var firmRate = await firmRateRes.Content.ReadFromJsonAsync<RateCardDto>();
        Assert.NotNull(firmRate);
        Assert.Equal("FirmDefault", firmRate.Scope);
        Assert.Equal(250m, firmRate.HourlyRate);

        var eff1 = await client.GetFromJsonAsync<EffectiveRateResponse>(
            $"/api/rates/effective?matterId={matter.Id}&asOf=2026-12-20");
        Assert.NotNull(eff1);
        Assert.Equal("FirmDefault", eff1.Scope);
        Assert.Equal(250m, eff1.HourlyRate);
        Assert.Equal(admin.Id, eff1.UserId);

        // 2. User default ($350/hr) overrides Firm default
        var userRateRes = await client.PostAsJsonAsync("/api/rates", new UpsertRateCardRequest(
            MatterId: null,
            UserId: admin.Id,
            HourlyRate: 350m,
            EffectiveFrom: new DateOnly(2026, 1, 1),
            EffectiveTo: null,
            Notes: "Partner rate"));
        Assert.Equal(HttpStatusCode.Created, userRateRes.StatusCode);
        var userRate = await userRateRes.Content.ReadFromJsonAsync<RateCardDto>();
        Assert.NotNull(userRate);
        Assert.Equal("UserDefault", userRate.Scope);

        var eff2 = await client.GetFromJsonAsync<EffectiveRateResponse>(
            $"/api/rates/effective?matterId={matter.Id}&userId={admin.Id}&asOf=2026-12-20");
        Assert.NotNull(eff2);
        Assert.Equal("UserDefault", eff2.Scope);
        Assert.Equal(350m, eff2.HourlyRate);

        // 3. Matter default ($400/hr) overrides User default
        var matterRateRes = await client.PostAsJsonAsync("/api/rates", new UpsertRateCardRequest(
            MatterId: matter.Id,
            UserId: null,
            HourlyRate: 400m,
            EffectiveFrom: new DateOnly(2026, 6, 1),
            EffectiveTo: null,
            Notes: "Complex litigation matter rate"));
        Assert.Equal(HttpStatusCode.Created, matterRateRes.StatusCode);
        var matterRate = await matterRateRes.Content.ReadFromJsonAsync<RateCardDto>();
        Assert.NotNull(matterRate);
        Assert.Equal("MatterDefault", matterRate.Scope);

        var eff3 = await client.GetFromJsonAsync<EffectiveRateResponse>(
            $"/api/rates/effective?matterId={matter.Id}&userId={admin.Id}&asOf=2026-12-20");
        Assert.NotNull(eff3);
        Assert.Equal("MatterDefault", eff3.Scope);
        Assert.Equal(400m, eff3.HourlyRate);

        // Prior to matter rate effective date, User default applies
        var effPrior = await client.GetFromJsonAsync<EffectiveRateResponse>(
            $"/api/rates/effective?matterId={matter.Id}&userId={admin.Id}&asOf=2026-03-15");
        Assert.NotNull(effPrior);
        Assert.Equal("UserDefault", effPrior.Scope);
        Assert.Equal(350m, effPrior.HourlyRate);

        // 4. Matter+User override ($500/hr) overrides Matter default
        var overrideRateRes = await client.PostAsJsonAsync("/api/rates", new UpsertRateCardRequest(
            MatterId: matter.Id,
            UserId: admin.Id,
            HourlyRate: 500m,
            EffectiveFrom: new DateOnly(2026, 12, 1),
            EffectiveTo: new DateOnly(2026, 12, 31),
            Notes: "Trial override"));
        Assert.Equal(HttpStatusCode.Created, overrideRateRes.StatusCode);
        var overrideRate = await overrideRateRes.Content.ReadFromJsonAsync<RateCardDto>();
        Assert.NotNull(overrideRate);
        Assert.Equal("MatterUserOverride", overrideRate.Scope);

        var eff4 = await client.GetFromJsonAsync<EffectiveRateResponse>(
            $"/api/rates/effective?matterId={matter.Id}&userId={admin.Id}&asOf=2026-12-20");
        Assert.NotNull(eff4);
        Assert.Equal("MatterUserOverride", eff4.Scope);
        Assert.Equal(500m, eff4.HourlyRate);

        // Update override rate to $525/hr
        var updateRes = await client.PutAsJsonAsync($"/api/rates/{overrideRate.Id}", new UpsertRateCardRequest(
            MatterId: matter.Id,
            UserId: admin.Id,
            HourlyRate: 525m,
            EffectiveFrom: new DateOnly(2026, 12, 1),
            EffectiveTo: new DateOnly(2026, 12, 31),
            Notes: "Updated trial override"));
        Assert.Equal(HttpStatusCode.OK, updateRes.StatusCode);
        var updated = await updateRes.Content.ReadFromJsonAsync<RateCardDto>();
        Assert.NotNull(updated);
        Assert.Equal(525m, updated.HourlyRate);

        // List with scope filter
        var overrides = await client.GetFromJsonAsync<List<RateCardDto>>("/api/rates?scope=MatterUserOverride");
        Assert.NotNull(overrides);
        Assert.Single(overrides);
        Assert.Equal(overrideRate.Id, overrides[0].Id);

        // Delete override -> falls back to MatterDefault ($400)
        var deleteRes = await client.DeleteAsync($"/api/rates/{overrideRate.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteRes.StatusCode);

        var effAfterDelete = await client.GetFromJsonAsync<EffectiveRateResponse>(
            $"/api/rates/effective?matterId={matter.Id}&userId={admin.Id}&asOf=2026-12-20");
        Assert.NotNull(effAfterDelete);
        Assert.Equal("MatterDefault", effAfterDelete.Scope);
        Assert.Equal(400m, effAfterDelete.HourlyRate);
    }

    [Fact]
    public async Task Cross_tenant_rate_card_access_and_resolution_return_404()
    {
        using var firmAClient = _factory.CreateBrowserClient();
        var adminA = await RegisterFirmAsync(firmAClient, "Rates Tenant A");
        var matterA = await CreateMatterAsync(firmAClient, "Tenant A Matter");

        var createARes = await firmAClient.PostAsJsonAsync("/api/rates", new UpsertRateCardRequest(
            MatterId: matterA.Id,
            UserId: adminA.Id,
            HourlyRate: 450m,
            EffectiveFrom: new DateOnly(2026, 1, 1),
            EffectiveTo: null,
            Notes: "Secret A rate"));
        Assert.Equal(HttpStatusCode.Created, createARes.StatusCode);
        var rateA = await createARes.Content.ReadFromJsonAsync<RateCardDto>();
        Assert.NotNull(rateA);

        using var firmBClient = _factory.CreateBrowserClient();
        await RegisterFirmAsync(firmBClient, "Rates Tenant B");

        // Cross-tenant GET/PUT/DELETE on rate card -> 404
        Assert.Equal(HttpStatusCode.NotFound, (await firmBClient.GetAsync($"/api/rates/{rateA.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await firmBClient.PutAsJsonAsync($"/api/rates/{rateA.Id}", new UpsertRateCardRequest(
            null, null, 100m, new DateOnly(2026, 1, 1), null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await firmBClient.DeleteAsync($"/api/rates/{rateA.Id}")).StatusCode);

        // Cross-tenant list does not leak Firm A rate cards
        var listB = await firmBClient.GetFromJsonAsync<List<RateCardDto>>("/api/rates");
        Assert.NotNull(listB);
        Assert.Empty(listB);

        // Cross-tenant matter/user references on create -> 404
        var badMatterRes = await firmBClient.PostAsJsonAsync("/api/rates", new UpsertRateCardRequest(
            matterA.Id, null, 300m, new DateOnly(2026, 1, 1), null, null));
        Assert.Equal(HttpStatusCode.NotFound, badMatterRes.StatusCode);

        var badUserRes = await firmBClient.PostAsJsonAsync("/api/rates", new UpsertRateCardRequest(
            null, adminA.Id, 300m, new DateOnly(2026, 1, 1), null, null));
        Assert.Equal(HttpStatusCode.NotFound, badUserRes.StatusCode);

        // Cross-tenant effective rate resolution -> 404
        var effCrossRes = await firmBClient.GetAsync($"/api/rates/effective?matterId={matterA.Id}&asOf=2026-12-20");
        Assert.Equal(HttpStatusCode.NotFound, effCrossRes.StatusCode);
    }

    private static async Task<AuthUserResponse> RegisterFirmAsync(HttpClient client, string firmName)
    {
        var email = $"admin-{Guid.NewGuid():N}@rates.test";
        var res = await client.PostAsJsonAsync("/api/auth/register-firm", new RegisterFirmRequest(
            firmName,
            "Admin User",
            email,
            "Password123"));
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var payload = await res.Content.ReadFromJsonAsync<AuthUserResponse>();
        Assert.NotNull(payload);
        return payload;
    }

    private static async Task<MatterDetailDto> CreateMatterAsync(HttpClient client, string title)
    {
        var contactRes = await client.PostAsJsonAsync("/api/contacts", new UpsertContactRequest(
            "Organization", null, null, "Acme Corp", $"acme-{Guid.NewGuid():N}@rates.test", null, null, null));
        Assert.Equal(HttpStatusCode.Created, contactRes.StatusCode);
        var contact = await contactRes.Content.ReadFromJsonAsync<ContactDto>();
        Assert.NotNull(contact);

        var matterRes = await client.PostAsJsonAsync("/api/matters", new UpsertMatterRequest(
            Title: title,
            Description: null,
            ClientContactId: contact.Id,
            ResponsibleAttorneyId: null,
            PracticeAreaId: null,
            Status: "Open",
            BillingArrangement: "Hourly",
            FlatFeeAmount: null,
            RetainerTarget: null,
            OpenedDate: new DateOnly(2026, 1, 1),
            ClosedDate: null));
        Assert.Equal(HttpStatusCode.Created, matterRes.StatusCode);
        var matter = await matterRes.Content.ReadFromJsonAsync<MatterDetailDto>();
        Assert.NotNull(matter);
        return matter;
    }
}
