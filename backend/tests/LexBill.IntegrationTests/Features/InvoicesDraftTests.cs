using System.Net;
using System.Net.Http.Json;
using LexBill.Api.Features.Auth;
using LexBill.Api.Features.Contacts;
using LexBill.Api.Features.Expenses;
using LexBill.Api.Features.FirmSettings;
using LexBill.Api.Features.Invoices;
using LexBill.Api.Features.Matters;
using LexBill.Api.Features.Rates;
using LexBill.Api.Features.TimeEntries;
using LexBill.IntegrationTests.Infrastructure;

namespace LexBill.IntegrationTests.Features;

[Collection(PostgresCollection.Name)]
public sealed class InvoicesDraftTests(PostgresFixture postgres) : IAsyncLifetime
{
    private LexBillWebAppFactory _factory = null!;

    public async Task InitializeAsync()
    {
        _factory = new LexBillWebAppFactory(postgres.ConnectionString);
        await _factory.EnsureMigratedAsync();
    }

    public Task DisposeAsync() => _factory.DisposeAsync().AsTask();

    [Fact]
    public async Task Create_draft_locks_unbilled_entries_prevents_double_billing_and_validates_discount()
    {
        using var client = _factory.CreateBrowserClient();
        await RegisterFirmAsync(client, "Draft Alpha LLP");

        // Configure 10% tax on firm
        var settingsRes = await client.PutAsJsonAsync("/api/firm/settings", new UpdateFirmSettingsRequest(
            Name: "Draft Alpha LLP",
            Address: "100 Main St",
            TaxId: "12-3456789",
            AccentColorHex: "#1E3A5F",
            CurrencyCode: "USD",
            TaxLabel: "VAT",
            TaxPercent: 10m,
            TimeIncrementHours: 0.10m,
            InvoicePrefix: "INV-",
            PaymentTermsDays: 30,
            PaymentInstructions: "Wire to Account #12345"));
        settingsRes.EnsureSuccessStatusCode();

        var matter = await CreateMatterAsync(client, "Corporate Restructuring");
        await CreateFirmRateCardAsync(client, 300m);

        // Log a billable time entry (2.00 hrs @ $300 = $600)
        var teRes = await client.PostAsJsonAsync("/api/time-entries", new CreateTimeEntryRequest(
            MatterId: matter.Id,
            UserId: null,
            EntryDate: new DateOnly(2026, 12, 18),
            Hours: 2.00m,
            Description: "Drafted restructuring memo",
            IsBillable: true));
        teRes.EnsureSuccessStatusCode();
        var timeEntry = (await teRes.Content.ReadFromJsonAsync<TimeEntryDto>())!;

        // Log a billable expense ($150)
        var exRes = await client.PostAsJsonAsync("/api/expenses", new CreateExpenseRequest(
            MatterId: matter.Id,
            ExpenseDate: new DateOnly(2026, 12, 19),
            Category: "Filing Fee",
            Description: "Secretary of State filing",
            Amount: 150m,
            IsBillable: true));
        exRes.EnsureSuccessStatusCode();
        var expense = (await exRes.Content.ReadFromJsonAsync<ExpenseDto>())!;

        // Discount exceeding subtotal ($600 + $150 + $250 = $1000) must fail with 422
        var badDiscountRes = await client.PostAsJsonAsync("/api/invoices", new CreateDraftInvoiceRequest(
            MatterId: matter.Id,
            TimeEntryIds: [timeEntry.Id],
            ExpenseIds: [expense.Id],
            ManualLines: [new ManualInvoiceLineRequest("Flat closing fee", 1m, 250m)],
            DiscountAmount: 1000.01m));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badDiscountRes.StatusCode);

        // Entries must still be unbilled after failed creation
        var unbilledTe = await client.GetFromJsonAsync<TimeEntryDto>($"/api/time-entries/{timeEntry.Id}");
        Assert.Null(unbilledTe!.InvoiceLineId);

        // Valid draft creation: Subtotal = 1000, Discount = 100 -> Taxable = 900, Tax (10%) = 90, Total = 990
        var createRes = await client.PostAsJsonAsync("/api/invoices", new CreateDraftInvoiceRequest(
            MatterId: matter.Id,
            TimeEntryIds: [timeEntry.Id],
            ExpenseIds: [expense.Id],
            ManualLines: [new ManualInvoiceLineRequest("Flat closing fee", 1m, 250m)],
            IssueDate: new DateOnly(2026, 12, 20),
            DiscountAmount: 100m,
            Notes: "Thank you for your business."));
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);

        var draft = await createRes.Content.ReadFromJsonAsync<InvoiceDetailDto>();
        Assert.NotNull(draft);
        Assert.Equal("Draft", draft.Status);
        Assert.Null(draft.InvoiceNumber);
        Assert.Equal(new DateOnly(2026, 12, 20), draft.IssueDate);
        Assert.Equal(new DateOnly(2027, 1, 19), draft.DueDate);
        Assert.Equal(1000m, draft.Subtotal);
        Assert.Equal(100m, draft.DiscountAmount);
        Assert.Equal(900m, draft.TaxableAmount);
        Assert.Equal(90m, draft.TaxAmount);
        Assert.Equal(990m, draft.TotalAmount);
        Assert.Equal(3, draft.Lines.Count);
        Assert.True(draft.Version > 0);

        // Confirm source entries are locked
        var lockedTe = await client.GetFromJsonAsync<TimeEntryDto>($"/api/time-entries/{timeEntry.Id}");
        var lockedEx = await client.GetFromJsonAsync<ExpenseDto>($"/api/expenses/{expense.Id}");
        Assert.NotNull(lockedTe!.InvoiceLineId);
        Assert.NotNull(lockedEx!.InvoiceLineId);

        // Attempting to double-bill the same time entry or expense returns 409 Conflict
        var doubleBillTeRes = await client.PostAsJsonAsync("/api/invoices", new CreateDraftInvoiceRequest(
            MatterId: matter.Id,
            TimeEntryIds: [timeEntry.Id]));
        Assert.Equal(HttpStatusCode.Conflict, doubleBillTeRes.StatusCode);

        var doubleBillExRes = await client.PostAsJsonAsync("/api/invoices", new CreateDraftInvoiceRequest(
            MatterId: matter.Id,
            ExpenseIds: [expense.Id]));
        Assert.Equal(HttpStatusCode.Conflict, doubleBillExRes.StatusCode);
    }

    [Fact]
    public async Task Update_draft_enforces_xmin_concurrency_and_delete_releases_entries()
    {
        using var client = _factory.CreateBrowserClient();
        await RegisterFirmAsync(client, "Draft Concurrency LLP");
        var matter = await CreateMatterAsync(client, "IP Licensing");
        await CreateFirmRateCardAsync(client, 400m);

        var teRes = await client.PostAsJsonAsync("/api/time-entries", new CreateTimeEntryRequest(
            MatterId: matter.Id,
            UserId: null,
            EntryDate: new DateOnly(2026, 12, 18),
            Hours: 1.50m,
            Description: "License review",
            IsBillable: true));
        var timeEntry = (await teRes.Content.ReadFromJsonAsync<TimeEntryDto>())!;

        var exRes = await client.PostAsJsonAsync("/api/expenses", new CreateExpenseRequest(
            MatterId: matter.Id,
            ExpenseDate: new DateOnly(2026, 12, 18),
            Category: "Search",
            Description: "USPTO trademark search",
            Amount: 200m,
            IsBillable: true));
        var expense = (await exRes.Content.ReadFromJsonAsync<ExpenseDto>())!;

        // Subtotal = 600 + 200 = 800
        var createRes = await client.PostAsJsonAsync("/api/invoices", new CreateDraftInvoiceRequest(
            MatterId: matter.Id,
            TimeEntryIds: [timeEntry.Id],
            ExpenseIds: [expense.Id],
            IssueDate: new DateOnly(2026, 12, 20),
            DueDate: new DateOnly(2027, 1, 19)));
        var draft = (await createRes.Content.ReadFromJsonAsync<InvoiceDetailDto>())!;
        var originalVersion = draft.Version;

        // First update succeeds with originalVersion
        var update1Res = await client.PutAsJsonAsync($"/api/invoices/{draft.Id}", new UpdateDraftInvoiceRequest(
            IssueDate: new DateOnly(2026, 12, 20),
            DueDate: new DateOnly(2027, 1, 25),
            DiscountAmount: 50m,
            Notes: "Updated notes",
            PaymentInstructions: "Pay via ACH",
            ExpectedVersion: originalVersion));
        Assert.Equal(HttpStatusCode.OK, update1Res.StatusCode);

        var updated1 = (await update1Res.Content.ReadFromJsonAsync<InvoiceDetailDto>())!;
        Assert.Equal(750m, updated1.TotalAmount);
        Assert.NotEqual(originalVersion, updated1.Version);

        // Stale update with originalVersion fails with 409 Conflict (xmin concurrency)
        var staleUpdateRes = await client.PutAsJsonAsync($"/api/invoices/{draft.Id}", new UpdateDraftInvoiceRequest(
            IssueDate: new DateOnly(2026, 12, 20),
            DueDate: new DateOnly(2027, 1, 30),
            DiscountAmount: 25m,
            ExpectedVersion: originalVersion));
        Assert.Equal(HttpStatusCode.Conflict, staleUpdateRes.StatusCode);

        // Delete draft releases linked entries
        var deleteRes = await client.DeleteAsync($"/api/invoices/{draft.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteRes.StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/invoices/{draft.Id}")).StatusCode);

        var releasedTe = await client.GetFromJsonAsync<TimeEntryDto>($"/api/time-entries/{timeEntry.Id}");
        var releasedEx = await client.GetFromJsonAsync<ExpenseDto>($"/api/expenses/{expense.Id}");
        Assert.Null(releasedTe!.InvoiceLineId);
        Assert.Null(releasedEx!.InvoiceLineId);

        // Entries can now be billed on a new draft
        var rebillRes = await client.PostAsJsonAsync("/api/invoices", new CreateDraftInvoiceRequest(
            MatterId: matter.Id,
            TimeEntryIds: [timeEntry.Id],
            ExpenseIds: [expense.Id]));
        Assert.Equal(HttpStatusCode.Created, rebillRes.StatusCode);
    }

    [Fact]
    public async Task Cross_tenant_invoice_access_returns_404()
    {
        using var firmAClient = _factory.CreateBrowserClient();
        await RegisterFirmAsync(firmAClient, "Invoice Tenant A LLP");
        var matterA = await CreateMatterAsync(firmAClient, "Tenant A Matter");

        var createRes = await firmAClient.PostAsJsonAsync("/api/invoices", new CreateDraftInvoiceRequest(
            MatterId: matterA.Id,
            ManualLines: [new ManualInvoiceLineRequest("Retainer milestone", 1m, 1500m)]));
        var invoiceA = (await createRes.Content.ReadFromJsonAsync<InvoiceDetailDto>())!;

        using var firmBClient = _factory.CreateBrowserClient();
        await RegisterFirmAsync(firmBClient, "Invoice Tenant B LLP");

        Assert.Equal(HttpStatusCode.NotFound, (await firmBClient.GetAsync($"/api/invoices/{invoiceA.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await firmBClient.DeleteAsync($"/api/invoices/{invoiceA.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await firmBClient.PutAsJsonAsync($"/api/invoices/{invoiceA.Id}",
            new UpdateDraftInvoiceRequest(
                new DateOnly(2026, 12, 20),
                new DateOnly(2027, 1, 19),
                0m))).StatusCode);
    }

    private static async Task RegisterFirmAsync(HttpClient client, string firmName)
    {
        var unique = Guid.NewGuid().ToString("N")[..8];
        var res = await client.PostAsJsonAsync("/api/auth/register-firm", new RegisterFirmRequest(
            FirmName: firmName,
            FullName: "Admin User",
            Email: $"admin-{unique}@example.com",
            Password: "Password123"));
        res.EnsureSuccessStatusCode();
    }

    private static async Task<MatterDetailDto> CreateMatterAsync(HttpClient client, string title)
    {
        var contactRes = await client.PostAsJsonAsync("/api/contacts", new UpsertContactRequest(
            "Organization", null, null, $"Client for {title}", $"client-{Guid.NewGuid():N}@invoice.test", null, null, null));
        contactRes.EnsureSuccessStatusCode();
        var contact = (await contactRes.Content.ReadFromJsonAsync<ContactDto>())!;

        var matterRes = await client.PostAsJsonAsync("/api/matters", new UpsertMatterRequest(
            title, null, contact.Id, null, null, "Open", "Hourly", null, null, new DateOnly(2026, 1, 1), null));
        matterRes.EnsureSuccessStatusCode();
        return (await matterRes.Content.ReadFromJsonAsync<MatterDetailDto>())!;
    }

    private static async Task CreateFirmRateCardAsync(HttpClient client, decimal hourlyRate)
    {
        var res = await client.PostAsJsonAsync("/api/rates", new UpsertRateCardRequest(
            MatterId: null,
            UserId: null,
            HourlyRate: hourlyRate,
            EffectiveFrom: new DateOnly(2026, 1, 1),
            EffectiveTo: null,
            Notes: null));
        res.EnsureSuccessStatusCode();
    }
}
