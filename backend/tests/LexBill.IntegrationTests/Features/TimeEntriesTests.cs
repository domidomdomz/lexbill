using System.Net;
using System.Net.Http.Json;
using LexBill.Api.Features.Auth;
using LexBill.Api.Features.Contacts;
using LexBill.Api.Features.FirmSettings;
using LexBill.Api.Features.Matters;
using LexBill.Api.Features.Rates;
using LexBill.Api.Features.TimeEntries;
using LexBill.Api.Persistence;
using LexBill.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LexBill.IntegrationTests.Features;

[Collection(PostgresCollection.Name)]
public sealed class TimeEntriesTests(PostgresFixture postgres) : IAsyncLifetime
{
    private LexBillWebAppFactory _factory = null!;

    public async Task InitializeAsync()
    {
        _factory = new LexBillWebAppFactory(postgres.ConnectionString);
        await _factory.EnsureMigratedAsync();
    }

    public Task DisposeAsync() => _factory.DisposeAsync().AsTask();

    [Fact]
    public async Task Manual_entry_rounds_up_snapshots_rate_and_returns_422_when_rate_missing()
    {
        using var client = _factory.CreateBrowserClient();
        var admin = await RegisterFirmAsync(client, "Time Alpha LLP");
        var matter = await CreateMatterAsync(client, "Patent Filing");

        // No rate card yet -> billable manual entry returns 422
        var missingRateRes = await client.PostAsJsonAsync("/api/time-entries", new CreateTimeEntryRequest(
            MatterId: matter.Id,
            UserId: null,
            EntryDate: new DateOnly(2026, 12, 20),
            Hours: 0.12m,
            Description: "Draft patent claims",
            IsBillable: true));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, missingRateRes.StatusCode);

        // Non-billable entry succeeds without a rate card
        var nonBillableRes = await client.PostAsJsonAsync("/api/time-entries", new CreateTimeEntryRequest(
            MatterId: matter.Id,
            UserId: null,
            EntryDate: new DateOnly(2026, 12, 20),
            Hours: 0.12m,
            Description: "Internal status sync",
            IsBillable: false));
        Assert.Equal(HttpStatusCode.Created, nonBillableRes.StatusCode);
        var nonBillable = await nonBillableRes.Content.ReadFromJsonAsync<TimeEntryDto>();
        Assert.NotNull(nonBillable);
        Assert.Equal(0.20m, nonBillable.RoundedHours);
        Assert.Equal(0m, nonBillable.HourlyRate);
        Assert.Equal(0m, nonBillable.Amount);

        // Add firm default rate ($350/hr)
        await CreateRateCardAsync(client, null, null, 350m);

        // Billable entry: 0.12h rounds up to 0.20h at 0.10 increment -> 0.20 * 350 = 70.00
        var createRes = await client.PostAsJsonAsync("/api/time-entries", new CreateTimeEntryRequest(
            MatterId: matter.Id,
            UserId: admin.Id,
            EntryDate: new DateOnly(2026, 12, 20),
            Hours: 0.12m,
            Description: "Draft patent claims",
            IsBillable: true));
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var entry = await createRes.Content.ReadFromJsonAsync<TimeEntryDto>();
        Assert.NotNull(entry);
        Assert.Equal(0.12m, entry.RawHours);
        Assert.Equal(0.20m, entry.RoundedHours);
        Assert.Equal(350m, entry.HourlyRate);
        Assert.Equal(70.00m, entry.Amount);
        Assert.False(entry.IsRunning);

        // Adding a higher override rate later does NOT alter the already-snapshotted entry
        await CreateRateCardAsync(client, matter.Id, admin.Id, 600m);
        var fetched = await client.GetFromJsonAsync<TimeEntryDto>($"/api/time-entries/{entry.Id}");
        Assert.NotNull(fetched);
        Assert.Equal(350m, fetched.HourlyRate);
        Assert.Equal(70.00m, fetched.Amount);
    }

    [Fact]
    public async Task Live_timer_enforces_single_active_timer_and_snapshots_on_stop()
    {
        using var client = _factory.CreateBrowserClient();
        await RegisterFirmAsync(client, "Timer Beta LLP");
        var matter = await CreateMatterAsync(client, "M&A Advisory");
        await CreateRateCardAsync(client, null, null, 400m);

        // No active timer initially -> 204
        var initialActive = await client.GetAsync("/api/time-entries/timer/active");
        Assert.Equal(HttpStatusCode.NoContent, initialActive.StatusCode);

        // Stopping when none running -> 404
        var stopNoneRes = await client.PostAsJsonAsync("/api/time-entries/timer/stop", new StopTimerRequest());
        Assert.Equal(HttpStatusCode.NotFound, stopNoneRes.StatusCode);

        // Start timer -> 201
        var startRes = await client.PostAsJsonAsync("/api/time-entries/timer/start", new StartTimerRequest(
            MatterId: matter.Id,
            Description: "Client negotiation call",
            IsBillable: true));
        Assert.Equal(HttpStatusCode.Created, startRes.StatusCode);
        var started = await startRes.Content.ReadFromJsonAsync<TimeEntryDto>();
        Assert.NotNull(started);
        Assert.True(started.IsRunning);
        Assert.NotNull(started.TimerStartedAt);
        Assert.Null(started.TimerStoppedAt);

        // Active timer endpoint returns it
        var activeRes = await client.GetFromJsonAsync<TimeEntryDto>("/api/time-entries/timer/active");
        Assert.NotNull(activeRes);
        Assert.Equal(started.Id, activeRes.Id);

        // Second start while running -> 409 Conflict
        var secondStartRes = await client.PostAsJsonAsync("/api/time-entries/timer/start", new StartTimerRequest(
            MatterId: matter.Id,
            Description: "Second timer"));
        Assert.Equal(HttpStatusCode.Conflict, secondStartRes.StatusCode);

        // Editing a running timer -> 409 Conflict
        var editRunningRes = await client.PutAsJsonAsync($"/api/time-entries/{started.Id}", new UpdateTimeEntryRequest(
            MatterId: matter.Id,
            EntryDate: started.EntryDate,
            Hours: 1.0m,
            Description: "Try editing while running",
            IsBillable: true));
        Assert.Equal(HttpStatusCode.Conflict, editRunningRes.StatusCode);

        // Stop timer -> rounds up to at least 1 increment (0.10h) and snapshots rate ($400 * 0.10 = $40)
        var stopRes = await client.PostAsJsonAsync("/api/time-entries/timer/stop", new StopTimerRequest(
            Description: "Client negotiation call - finalized"));
        Assert.Equal(HttpStatusCode.OK, stopRes.StatusCode);
        var stopped = await stopRes.Content.ReadFromJsonAsync<TimeEntryDto>();
        Assert.NotNull(stopped);
        Assert.False(stopped.IsRunning);
        Assert.NotNull(stopped.TimerStoppedAt);
        Assert.Equal("Client negotiation call - finalized", stopped.Description);
        Assert.True(stopped.RoundedHours >= 0.10m);
        Assert.Equal(400m, stopped.HourlyRate);
        Assert.Equal(Math.Round(stopped.RoundedHours * 400m, 2, MidpointRounding.AwayFromZero), stopped.Amount);

        // Active timer is now empty -> 204
        var afterStopActive = await client.GetAsync("/api/time-entries/timer/active");
        Assert.Equal(HttpStatusCode.NoContent, afterStopActive.StatusCode);
    }

    [Fact]
    public async Task Billed_time_entry_cannot_be_edited_or_deleted()
    {
        using var client = _factory.CreateBrowserClient();
        await RegisterFirmAsync(client, "Billed Gamma LLP");
        var matter = await CreateMatterAsync(client, "Contract Review");
        await CreateRateCardAsync(client, null, null, 300m);

        var createRes = await client.PostAsJsonAsync("/api/time-entries", new CreateTimeEntryRequest(
            matter.Id, null, new DateOnly(2026, 12, 20), 1.0m, "Review MSA", true));
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var entry = await createRes.Content.ReadFromJsonAsync<TimeEntryDto>();
        Assert.NotNull(entry);

        // Mark entry as billed directly in DB
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.TimeEntries
                .IgnoreQueryFilters()
                .Where(t => t.Id == entry.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.InvoiceLineId, Guid.NewGuid()));
        }

        var editRes = await client.PutAsJsonAsync($"/api/time-entries/{entry.Id}", new UpdateTimeEntryRequest(
            matter.Id, new DateOnly(2026, 12, 20), 2.0m, "Attempted edit", true));
        Assert.Equal(HttpStatusCode.Conflict, editRes.StatusCode);

        var deleteRes = await client.DeleteAsync($"/api/time-entries/{entry.Id}");
        Assert.Equal(HttpStatusCode.Conflict, deleteRes.StatusCode);
    }

    [Fact]
    public async Task Role_edit_rules_enforce_own_entries_for_attorney_and_all_for_billing()
    {
        using var adminClient = _factory.CreateBrowserClient();
        var admin = await RegisterFirmAsync(adminClient, "Roles Delta LLP");
        var matter = await CreateMatterAsync(adminClient, "Employment Dispute");
        await CreateRateCardAsync(adminClient, null, null, 250m);

        // Create Attorney and Billing users
        var attorneyEmail = $"attorney-{Guid.NewGuid():N}@time.test";
        var billingEmail = $"billing-{Guid.NewGuid():N}@time.test";

        var createAttRes = await adminClient.PostAsJsonAsync("/api/firm/users", new CreateFirmUserRequest(
            "Jane Attorney", attorneyEmail, "Password123", "Attorney"));
        Assert.Equal(HttpStatusCode.Created, createAttRes.StatusCode);
        var attorneyUser = await createAttRes.Content.ReadFromJsonAsync<FirmUserDto>();
        Assert.NotNull(attorneyUser);

        var createBillRes = await adminClient.PostAsJsonAsync("/api/firm/users", new CreateFirmUserRequest(
            "Bob Billing", billingEmail, "Password123", "Billing"));
        Assert.Equal(HttpStatusCode.Created, createBillRes.StatusCode);

        // Admin logs an entry
        var adminEntryRes = await adminClient.PostAsJsonAsync("/api/time-entries", new CreateTimeEntryRequest(
            matter.Id, null, new DateOnly(2026, 12, 20), 1.0m, "Admin work", true));
        Assert.Equal(HttpStatusCode.Created, adminEntryRes.StatusCode);
        var adminEntry = await adminEntryRes.Content.ReadFromJsonAsync<TimeEntryDto>();
        Assert.NotNull(adminEntry);

        // Login as Attorney
        using var attorneyClient = _factory.CreateBrowserClient();
        var attLoginRes = await attorneyClient.PostAsJsonAsync("/api/auth/login", new LoginRequest(attorneyEmail, "Password123"));
        Assert.Equal(HttpStatusCode.OK, attLoginRes.StatusCode);

        // Attorney cannot log time for Admin -> 403
        var forOtherRes = await attorneyClient.PostAsJsonAsync("/api/time-entries", new CreateTimeEntryRequest(
            matter.Id, admin.Id, new DateOnly(2026, 12, 20), 0.5m, "On behalf of admin", true));
        Assert.Equal(HttpStatusCode.Forbidden, forOtherRes.StatusCode);

        // Attorney cannot edit or delete Admin's entry -> 403
        var attEditAdminRes = await attorneyClient.PutAsJsonAsync($"/api/time-entries/{adminEntry.Id}", new UpdateTimeEntryRequest(
            matter.Id, new DateOnly(2026, 12, 20), 2.0m, "Hack admin entry", true));
        Assert.Equal(HttpStatusCode.Forbidden, attEditAdminRes.StatusCode);

        var attDelAdminRes = await attorneyClient.DeleteAsync($"/api/time-entries/{adminEntry.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, attDelAdminRes.StatusCode);

        // Attorney logs and edits own entry -> 201 / 200
        var attEntryRes = await attorneyClient.PostAsJsonAsync("/api/time-entries", new CreateTimeEntryRequest(
            matter.Id, null, new DateOnly(2026, 12, 20), 0.5m, "Attorney research", true));
        Assert.Equal(HttpStatusCode.Created, attEntryRes.StatusCode);
        var attEntry = await attEntryRes.Content.ReadFromJsonAsync<TimeEntryDto>();
        Assert.NotNull(attEntry);

        var attEditOwnRes = await attorneyClient.PutAsJsonAsync($"/api/time-entries/{attEntry.Id}", new UpdateTimeEntryRequest(
            matter.Id, new DateOnly(2026, 12, 20), 0.75m, "Updated research", true));
        Assert.Equal(HttpStatusCode.OK, attEditOwnRes.StatusCode);

        // Login as Billing -> CAN edit & delete Attorney's entry, and log on behalf of Attorney
        using var billingClient = _factory.CreateBrowserClient();
        var billLoginRes = await billingClient.PostAsJsonAsync("/api/auth/login", new LoginRequest(billingEmail, "Password123"));
        Assert.Equal(HttpStatusCode.OK, billLoginRes.StatusCode);

        var billEditAttRes = await billingClient.PutAsJsonAsync($"/api/time-entries/{attEntry.Id}", new UpdateTimeEntryRequest(
            matter.Id, new DateOnly(2026, 12, 20), 1.0m, "Billing adjusted", true));
        Assert.Equal(HttpStatusCode.OK, billEditAttRes.StatusCode);

        var billForAttRes = await billingClient.PostAsJsonAsync("/api/time-entries", new CreateTimeEntryRequest(
            matter.Id, attorneyUser.Id, new DateOnly(2026, 12, 20), 0.3m, "Logged by billing", true));
        Assert.Equal(HttpStatusCode.Created, billForAttRes.StatusCode);

        var billDelAttRes = await billingClient.DeleteAsync($"/api/time-entries/{attEntry.Id}");
        Assert.Equal(HttpStatusCode.NoContent, billDelAttRes.StatusCode);
    }

    [Fact]
    public async Task Cross_tenant_time_entry_and_timer_access_returns_404()
    {
        using var firmAClient = _factory.CreateBrowserClient();
        await RegisterFirmAsync(firmAClient, "Time Tenant A");
        var matterA = await CreateMatterAsync(firmAClient, "Tenant A Matter");
        await CreateRateCardAsync(firmAClient, null, null, 300m);

        var createARes = await firmAClient.PostAsJsonAsync("/api/time-entries", new CreateTimeEntryRequest(
            matterA.Id, null, new DateOnly(2026, 12, 20), 1.0m, "Secret work", true));
        Assert.Equal(HttpStatusCode.Created, createARes.StatusCode);
        var entryA = await createARes.Content.ReadFromJsonAsync<TimeEntryDto>();
        Assert.NotNull(entryA);

        using var firmBClient = _factory.CreateBrowserClient();
        await RegisterFirmAsync(firmBClient, "Time Tenant B");
        await CreateRateCardAsync(firmBClient, null, null, 300m);

        // Cross-tenant GET/PUT/DELETE -> 404
        Assert.Equal(HttpStatusCode.NotFound, (await firmBClient.GetAsync($"/api/time-entries/{entryA.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await firmBClient.PutAsJsonAsync($"/api/time-entries/{entryA.Id}", new UpdateTimeEntryRequest(
            matterA.Id, new DateOnly(2026, 12, 20), 1.0m, "Hack", true))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await firmBClient.DeleteAsync($"/api/time-entries/{entryA.Id}")).StatusCode);

        // Cross-tenant list does not leak Firm A entries
        var listB = await firmBClient.GetFromJsonAsync<List<TimeEntryDto>>("/api/time-entries");
        Assert.NotNull(listB);
        Assert.Empty(listB);

        // Cross-tenant matter reference on create or timer start -> 404
        var createCrossRes = await firmBClient.PostAsJsonAsync("/api/time-entries", new CreateTimeEntryRequest(
            matterA.Id, null, new DateOnly(2026, 12, 20), 1.0m, "Cross matter", true));
        Assert.Equal(HttpStatusCode.NotFound, createCrossRes.StatusCode);

        var timerCrossRes = await firmBClient.PostAsJsonAsync("/api/time-entries/timer/start", new StartTimerRequest(
            matterA.Id, "Cross timer"));
        Assert.Equal(HttpStatusCode.NotFound, timerCrossRes.StatusCode);
    }

    private static async Task<AuthUserResponse> RegisterFirmAsync(HttpClient client, string firmName)
    {
        var email = $"admin-{Guid.NewGuid():N}@time.test";
        var res = await client.PostAsJsonAsync("/api/auth/register-firm", new RegisterFirmRequest(
            firmName, "Admin User", email, "Password123"));
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var payload = await res.Content.ReadFromJsonAsync<AuthUserResponse>();
        Assert.NotNull(payload);
        return payload;
    }

    private static async Task<MatterDetailDto> CreateMatterAsync(HttpClient client, string title)
    {
        var contactRes = await client.PostAsJsonAsync("/api/contacts", new UpsertContactRequest(
            "Organization", null, null, "Client Corp", $"client-{Guid.NewGuid():N}@time.test", null, null, null));
        Assert.Equal(HttpStatusCode.Created, contactRes.StatusCode);
        var contact = await contactRes.Content.ReadFromJsonAsync<ContactDto>();
        Assert.NotNull(contact);

        var matterRes = await client.PostAsJsonAsync("/api/matters", new UpsertMatterRequest(
            title, null, contact.Id, null, null, "Open", "Hourly", null, null, new DateOnly(2026, 1, 1), null));
        Assert.Equal(HttpStatusCode.Created, matterRes.StatusCode);
        var matter = await matterRes.Content.ReadFromJsonAsync<MatterDetailDto>();
        Assert.NotNull(matter);
        return matter;
    }

    private static async Task CreateRateCardAsync(HttpClient client, Guid? matterId, Guid? userId, decimal hourlyRate)
    {
        var res = await client.PostAsJsonAsync("/api/rates", new UpsertRateCardRequest(
            matterId, userId, hourlyRate, new DateOnly(2026, 1, 1), null, null));
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
    }
}
