using System.Net;
using System.Net.Http.Json;
using LexBill.Api.Features.Auth;
using LexBill.Api.Features.FirmSettings;
using LexBill.Api.Persistence;
using LexBill.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LexBill.IntegrationTests.Features;

[Collection(PostgresCollection.Name)]
public sealed class FirmSettingsTests(PostgresFixture postgres) : IAsyncLifetime
{
    private LexBillWebAppFactory _factory = null!;

    public async Task InitializeAsync()
    {
        _factory = new LexBillWebAppFactory(postgres.ConnectionString);
        await _factory.EnsureMigratedAsync();
    }

    public Task DisposeAsync() => _factory.DisposeAsync().AsTask();

    [Fact]
    public async Task Admin_can_update_firm_branding_and_billing_defaults()
    {
        using var client = _factory.CreateBrowserClient();
        await RegisterFirmAsync(client, "Alpha Law LLP");

        var initialResponse = await client.GetAsync("/api/firm/settings");
        Assert.Equal(HttpStatusCode.OK, initialResponse.StatusCode);
        var initial = await initialResponse.Content.ReadFromJsonAsync<FirmSettingsResponse>();
        Assert.NotNull(initial);
        Assert.Equal("Alpha Law LLP", initial.Name);
        Assert.Equal("USD", initial.CurrencyCode);
        Assert.Equal(0.10m, initial.TimeIncrementHours);

        var updateRequest = new UpdateFirmSettingsRequest(
            Name: "Alpha & Beta LLP",
            Address: "123 Counsel Way, Suite 500",
            TaxId: "TIN-98-7654321",
            AccentColorHex: "#0F766E",
            CurrencyCode: "PHP",
            TaxLabel: "VAT",
            TaxPercent: 12.00m,
            TimeIncrementHours: 0.25m,
            InvoicePrefix: "AB-",
            PaymentTermsDays: 15,
            PaymentInstructions: "Wire transfer to BPI Account #1234-5678.");

        var updateResponse = await client.PutAsJsonAsync("/api/firm/settings", updateRequest);
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        var updated = await updateResponse.Content.ReadFromJsonAsync<FirmSettingsResponse>();
        Assert.NotNull(updated);
        Assert.Equal("Alpha & Beta LLP", updated.Name);
        Assert.Equal("123 Counsel Way, Suite 500", updated.Address);
        Assert.Equal("TIN-98-7654321", updated.TaxId);
        Assert.Equal("#0F766E", updated.AccentColorHex);
        Assert.Equal("PHP", updated.CurrencyCode);
        Assert.Equal("VAT", updated.TaxLabel);
        Assert.Equal(12.00m, updated.TaxPercent);
        Assert.Equal(0.25m, updated.TimeIncrementHours);
        Assert.Equal("AB-", updated.InvoicePrefix);
        Assert.Equal(15, updated.PaymentTermsDays);
        Assert.Equal("Wire transfer to BPI Account #1234-5678.", updated.PaymentInstructions);
    }

    [Fact]
    public async Task NonAdmin_receives_403_on_settings_update()
    {
        using var adminClient = _factory.CreateBrowserClient();
        await RegisterFirmAsync(adminClient, "Role Test LLP");

        var attorneyEmail = $"attorney-{Guid.NewGuid():N}@lexbill.test";
        var createUserRes = await adminClient.PostAsJsonAsync("/api/firm/users", new CreateFirmUserRequest(
            FullName: "Jordan Counsel",
            Email: attorneyEmail,
            Password: "Password123",
            Role: "Attorney"));
        Assert.Equal(HttpStatusCode.Created, createUserRes.StatusCode);

        using var attorneyClient = _factory.CreateBrowserClient();
        var loginRes = await attorneyClient.PostAsJsonAsync("/api/auth/login", new LoginRequest(attorneyEmail, "Password123"));
        Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);

        // Non-admin can read settings
        var getRes = await attorneyClient.GetAsync("/api/firm/settings");
        Assert.Equal(HttpStatusCode.OK, getRes.StatusCode);

        // Non-admin gets 403 on update
        var putRes = await attorneyClient.PutAsJsonAsync("/api/firm/settings", new UpdateFirmSettingsRequest(
            Name: "Hijacked Name",
            Address: null,
            TaxId: null,
            AccentColorHex: "#1E3A5F",
            CurrencyCode: "USD",
            TaxLabel: "Tax",
            TaxPercent: 0m,
            TimeIncrementHours: 0.10m,
            InvoicePrefix: "INV-",
            PaymentTermsDays: 30,
            PaymentInstructions: null));
        Assert.Equal(HttpStatusCode.Forbidden, putRes.StatusCode);

        // Non-admin gets 403 on user list and practice area create
        var usersRes = await attorneyClient.GetAsync("/api/firm/users");
        Assert.Equal(HttpStatusCode.Forbidden, usersRes.StatusCode);

        var paRes = await attorneyClient.PostAsJsonAsync("/api/firm/practice-areas", new UpsertPracticeAreaRequest("Tax Law", true, 10));
        Assert.Equal(HttpStatusCode.Forbidden, paRes.StatusCode);
    }

    [Fact]
    public async Task FirmB_cannot_modify_or_delete_FirmA_practice_area_returns_404()
    {
        using var firmAClient = _factory.CreateBrowserClient();
        await RegisterFirmAsync(firmAClient, "Firm A LLP");

        var createRes = await firmAClient.PostAsJsonAsync("/api/firm/practice-areas", new UpsertPracticeAreaRequest(
            Name: "Maritime Law",
            IsActive: true,
            SortOrder: 10));
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var created = await createRes.Content.ReadFromJsonAsync<PracticeAreaDto>();
        Assert.NotNull(created);

        using var firmBClient = _factory.CreateBrowserClient();
        await RegisterFirmAsync(firmBClient, "Firm B LLP");

        var putRes = await firmBClient.PutAsJsonAsync($"/api/firm/practice-areas/{created.Id}", new UpsertPracticeAreaRequest(
            Name: "Stolen Area",
            IsActive: false,
            SortOrder: 1));
        Assert.Equal(HttpStatusCode.NotFound, putRes.StatusCode);

        var deleteRes = await firmBClient.DeleteAsync($"/api/firm/practice-areas/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, deleteRes.StatusCode);
    }

    [Fact]
    public async Task FirmB_cannot_modify_or_delete_FirmA_lead_stage_or_user_returns_404()
    {
        using var firmAClient = _factory.CreateBrowserClient();
        await RegisterFirmAsync(firmAClient, "Firm A2 LLP");

        var stageRes = await firmAClient.PostAsJsonAsync("/api/firm/lead-stages", new UpsertLeadStageRequest(
            Name: "Conflict Review",
            SortOrder: 10,
            IsWon: false,
            IsLost: false));
        Assert.Equal(HttpStatusCode.Created, stageRes.StatusCode);
        var stage = await stageRes.Content.ReadFromJsonAsync<LeadStageDto>();
        Assert.NotNull(stage);

        var userRes = await firmAClient.PostAsJsonAsync("/api/firm/users", new CreateFirmUserRequest(
            FullName: "Firm A Staff",
            Email: $"staff-{Guid.NewGuid():N}@lexbill.test",
            Password: "Password123",
            Role: "Staff"));
        Assert.Equal(HttpStatusCode.Created, userRes.StatusCode);
        var firmAUser = await userRes.Content.ReadFromJsonAsync<FirmUserDto>();
        Assert.NotNull(firmAUser);

        using var firmBClient = _factory.CreateBrowserClient();
        await RegisterFirmAsync(firmBClient, "Firm B2 LLP");

        var putStage = await firmBClient.PutAsJsonAsync($"/api/firm/lead-stages/{stage.Id}", new UpsertLeadStageRequest(
            Name: "Hacked Stage",
            SortOrder: 1,
            IsWon: false,
            IsLost: false));
        Assert.Equal(HttpStatusCode.NotFound, putStage.StatusCode);

        var delStage = await firmBClient.DeleteAsync($"/api/firm/lead-stages/{stage.Id}");
        Assert.Equal(HttpStatusCode.NotFound, delStage.StatusCode);

        var patchUser = await firmBClient.PatchAsJsonAsync($"/api/firm/users/{firmAUser.Id}", new UpdateFirmUserRequest(
            Role: "FirmAdmin",
            IsActive: false));
        Assert.Equal(HttpStatusCode.NotFound, patchUser.StatusCode);
    }

    [Fact]
    public async Task Admin_can_create_firm_user_with_Attorney_role_and_login()
    {
        using var adminClient = _factory.CreateBrowserClient();
        var admin = await RegisterFirmAsync(adminClient, "User Mgmt LLP");

        var email = $"counsel-{Guid.NewGuid():N}@lexbill.test";
        var createRes = await adminClient.PostAsJsonAsync("/api/firm/users", new CreateFirmUserRequest(
            FullName: "Elena Vance",
            Email: email,
            Password: "Password123",
            Role: "Attorney"));
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var created = await createRes.Content.ReadFromJsonAsync<FirmUserDto>();
        Assert.NotNull(created);
        Assert.Equal("Attorney", created.Role);
        Assert.True(created.IsActive);

        using var counselClient = _factory.CreateBrowserClient();
        var loginRes = await counselClient.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "Password123"));
        Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);
        var me = await loginRes.Content.ReadFromJsonAsync<AuthUserResponse>();
        Assert.NotNull(me);
        Assert.Equal("Attorney", me.Role);
        Assert.Equal(admin.Firm.Id, me.Firm.Id);

        // Admin can deactivate user and change role
        var patchRes = await adminClient.PatchAsJsonAsync($"/api/firm/users/{created.Id}", new UpdateFirmUserRequest(
            Role: "Billing",
            IsActive: false));
        Assert.Equal(HttpStatusCode.OK, patchRes.StatusCode);
        var patched = await patchRes.Content.ReadFromJsonAsync<FirmUserDto>();
        Assert.NotNull(patched);
        Assert.Equal("Billing", patched.Role);
        Assert.False(patched.IsActive);

        // Deactivated user can no longer log in
        using var secondLoginClient = _factory.CreateBrowserClient();
        var blockedLogin = await secondLoginClient.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "Password123"));
        Assert.Equal(HttpStatusCode.Unauthorized, blockedLogin.StatusCode);
    }

    [Fact]
    public async Task Demo_firm_blocks_mutating_users_with_403()
    {
        using var adminClient = _factory.CreateBrowserClient();
        var admin = await RegisterFirmAsync(adminClient, "Demo Guard LLP");

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var firm = await db.Firms.SingleAsync(f => f.Id == admin.Firm.Id);
            firm.IsDemo = true;
            await db.SaveChangesAsync();
        }

        var createRes = await adminClient.PostAsJsonAsync("/api/firm/users", new CreateFirmUserRequest(
            FullName: "Blocked User",
            Email: $"blocked-{Guid.NewGuid():N}@lexbill.test",
            Password: "Password123",
            Role: "Staff"));
        Assert.Equal(HttpStatusCode.Forbidden, createRes.StatusCode);
    }

    private static async Task<AuthUserResponse> RegisterFirmAsync(HttpClient client, string firmName)
    {
        var email = $"admin-{Guid.NewGuid():N}@lexbill.test";
        var response = await client.PostAsJsonAsync("/api/auth/register-firm", new RegisterFirmRequest(
            FirmName: firmName,
            FullName: $"{firmName} Admin",
            Email: email,
            Password: "Password123"));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<AuthUserResponse>();
        Assert.NotNull(payload);
        return payload;
    }
}
