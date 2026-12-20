using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using LexBill.Api.Common.Pdf;
using LexBill.Api.Domain.Billing;
using LexBill.Api.Features.Auth;
using LexBill.Api.Features.Contacts;
using LexBill.Api.Features.Expenses;
using LexBill.Api.Features.FirmSettings;
using LexBill.Api.Features.Invoices;
using LexBill.Api.Features.Matters;
using LexBill.Api.Features.Rates;
using LexBill.Api.Features.TimeEntries;
using LexBill.Api.Persistence;
using LexBill.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LexBill.IntegrationTests.Features;

[Collection(PostgresCollection.Name)]
public sealed class InvoicesLifecycleTests(PostgresFixture postgres) : IAsyncLifetime
{
    private LexBillWebAppFactory _factory = null!;

    public async Task InitializeAsync()
    {
        _factory = new LexBillWebAppFactory(postgres.ConnectionString);
        await _factory.EnsureMigratedAsync();
    }

    public Task DisposeAsync() => _factory.DisposeAsync().AsTask();

    [Fact]
    public async Task Finalize_assigns_sequential_numbers_snapshots_branding_mints_token_generates_pdf_and_blocks_edits()
    {
        using var client = _factory.CreateBrowserClient();
        await RegisterFirmAsync(client, "Lifecycle Firm LLP");

        var settingsRes = await client.PutAsJsonAsync("/api/firm/settings", new UpdateFirmSettingsRequest(
            Name: "Lifecycle Firm LLP",
            Address: "500 Legal Plaza, Suite 200",
            TaxId: "99-8877665",
            AccentColorHex: "#1E3A5F",
            CurrencyCode: "USD",
            TaxLabel: "Sales Tax",
            TaxPercent: 8.25m,
            TimeIncrementHours: 0.10m,
            InvoicePrefix: "LEX-",
            PaymentTermsDays: 30,
            PaymentInstructions: "ACH Routing 021000021"));
        settingsRes.EnsureSuccessStatusCode();

        var matter = await CreateMatterAsync(client, "Series A Financing");
        await CreateFirmRateCardAsync(client, 350m);

        var te1 = await CreateTimeEntryAsync(client, matter.Id, 2.0m, "Drafted term sheet");
        var draft1Res = await client.PostAsJsonAsync("/api/invoices", new CreateDraftInvoiceRequest(
            MatterId: matter.Id,
            TimeEntryIds: [te1.Id],
            IssueDate: new DateOnly(2026, 12, 20),
            DueDate: new DateOnly(2027, 1, 19)));
        draft1Res.EnsureSuccessStatusCode();
        var draft1 = (await draft1Res.Content.ReadFromJsonAsync<InvoiceDetailDto>())!;

        // Finalize first invoice
        var fin1Res = await client.PostAsync($"/api/invoices/{draft1.Id}/finalize", null);
        Assert.Equal(HttpStatusCode.OK, fin1Res.StatusCode);

        var finalized1 = (await fin1Res.Content.ReadFromJsonAsync<InvoiceDetailDto>())!;
        Assert.Equal("Finalized", finalized1.Status);
        Assert.Equal("LEX-2026-0001", finalized1.InvoiceNumber);
        Assert.NotNull(finalized1.FinalizedAt);
        Assert.NotNull(finalized1.PdfAttachmentId);
        Assert.NotNull(finalized1.PublicToken);
        // 32 random bytes base64url encoded without padding = 43 URL-safe chars
        Assert.Equal(43, finalized1.PublicToken.Length);
        Assert.DoesNotContain('+', finalized1.PublicToken);
        Assert.DoesNotContain('/', finalized1.PublicToken);
        Assert.DoesNotContain('=', finalized1.PublicToken);

        // Verify valid PDF bytes saved via IFileStorage and downloadable
        var pdfRes = await client.GetAsync($"/api/invoices/{draft1.Id}/pdf");
        Assert.Equal(HttpStatusCode.OK, pdfRes.StatusCode);
        Assert.Equal("application/pdf", pdfRes.Content.Headers.ContentType?.MediaType);
        var pdfBytes = await pdfRes.Content.ReadAsByteArrayAsync();
        Assert.True(pdfBytes.Length > 500, "Expected non-trivial generated PDF bytes.");
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfBytes, 0, 5));

        // Verify firm and client snapshots persisted on the invoice
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var entity = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == draft1.Id);
            Assert.NotNull(entity.FirmSnapshotJson);
            Assert.NotNull(entity.ClientSnapshotJson);

            var firmSnapshot = JsonSerializer.Deserialize<FirmInvoiceSnapshot>(entity.FirmSnapshotJson!);
            var clientSnapshot = JsonSerializer.Deserialize<ClientInvoiceSnapshot>(entity.ClientSnapshotJson!);
            Assert.Equal("Lifecycle Firm LLP", firmSnapshot!.Name);
            Assert.Equal("99-8877665", firmSnapshot.TaxId);
            Assert.Equal("#1E3A5F", firmSnapshot.AccentColorHex);
            Assert.Contains("Series A Financing", clientSnapshot!.DisplayName);
        }

        // Editing, deleting, or re-finalizing a finalized invoice must return 409 Conflict
        var editRes = await client.PutAsJsonAsync($"/api/invoices/{draft1.Id}", new UpdateDraftInvoiceRequest(
            new DateOnly(2026, 12, 20), new DateOnly(2027, 1, 25), 0m));
        Assert.Equal(HttpStatusCode.Conflict, editRes.StatusCode);

        var deleteRes = await client.DeleteAsync($"/api/invoices/{draft1.Id}");
        Assert.Equal(HttpStatusCode.Conflict, deleteRes.StatusCode);

        var reFinRes = await client.PostAsync($"/api/invoices/{draft1.Id}/finalize", null);
        Assert.Equal(HttpStatusCode.Conflict, reFinRes.StatusCode);

        // Finalize a second invoice in the same year -> sequential number 0002
        var draft2Res = await client.PostAsJsonAsync("/api/invoices", new CreateDraftInvoiceRequest(
            MatterId: matter.Id,
            ManualLines: [new ManualInvoiceLineRequest("Closing binder fee", 1m, 500m)],
            IssueDate: new DateOnly(2026, 12, 21),
            DueDate: new DateOnly(2027, 1, 20)));
        var draft2 = (await draft2Res.Content.ReadFromJsonAsync<InvoiceDetailDto>())!;

        var fin2Res = await client.PostAsync($"/api/invoices/{draft2.Id}/finalize", null);
        Assert.Equal(HttpStatusCode.OK, fin2Res.StatusCode);
        var finalized2 = (await fin2Res.Content.ReadFromJsonAsync<InvoiceDetailDto>())!;
        Assert.Equal("LEX-2026-0002", finalized2.InvoiceNumber);
        Assert.NotEqual(finalized1.PublicToken, finalized2.PublicToken);
    }

    [Fact]
    public async Task Void_releases_entries_and_blocks_draft_already_void_and_paid_invoices()
    {
        using var client = _factory.CreateBrowserClient();
        await RegisterFirmAsync(client, "Void Guardrails LLP");
        var matter = await CreateMatterAsync(client, "Commercial Litigation");
        await CreateFirmRateCardAsync(client, 400m);

        var te = await CreateTimeEntryAsync(client, matter.Id, 1.5m, "Motion to dismiss");
        var exRes = await client.PostAsJsonAsync("/api/expenses", new CreateExpenseRequest(
            MatterId: matter.Id,
            ExpenseDate: new DateOnly(2026, 12, 19),
            Category: "Court Fee",
            Description: "Filing fee",
            Amount: 120m,
            IsBillable: true));
        var expense = (await exRes.Content.ReadFromJsonAsync<ExpenseDto>())!;

        var draftRes = await client.PostAsJsonAsync("/api/invoices", new CreateDraftInvoiceRequest(
            MatterId: matter.Id,
            TimeEntryIds: [te.Id],
            ExpenseIds: [expense.Id],
            IssueDate: new DateOnly(2026, 12, 20)));
        var draft = (await draftRes.Content.ReadFromJsonAsync<InvoiceDetailDto>())!;

        // Voiding a Draft must fail with 409 Conflict
        var voidDraftRes = await client.PostAsJsonAsync($"/api/invoices/{draft.Id}/void", new VoidInvoiceRequest("Wrong status"));
        Assert.Equal(HttpStatusCode.Conflict, voidDraftRes.StatusCode);

        // Finalize, then Void
        (await client.PostAsync($"/api/invoices/{draft.Id}/finalize", null)).EnsureSuccessStatusCode();

        var voidRes = await client.PostAsJsonAsync($"/api/invoices/{draft.Id}/void", new VoidInvoiceRequest("Duplicate billing"));
        Assert.Equal(HttpStatusCode.OK, voidRes.StatusCode);

        var voided = (await voidRes.Content.ReadFromJsonAsync<InvoiceDetailDto>())!;
        Assert.Equal("Void", voided.Status);
        Assert.Equal("Duplicate billing", voided.VoidReason);
        Assert.NotNull(voided.VoidedAt);

        // Linked entries must be released back to unbilled
        var releasedTe = await client.GetFromJsonAsync<TimeEntryDto>($"/api/time-entries/{te.Id}");
        var releasedEx = await client.GetFromJsonAsync<ExpenseDto>($"/api/expenses/{expense.Id}");
        Assert.Null(releasedTe!.InvoiceLineId);
        Assert.Null(releasedEx!.InvoiceLineId);

        // Voiding an already void invoice must fail with 409 Conflict
        var voidAgainRes = await client.PostAsJsonAsync($"/api/invoices/{draft.Id}/void", new VoidInvoiceRequest("Again"));
        Assert.Equal(HttpStatusCode.Conflict, voidAgainRes.StatusCode);

        // Re-billing the released entries on a new draft succeeds
        var rebillRes = await client.PostAsJsonAsync("/api/invoices", new CreateDraftInvoiceRequest(
            MatterId: matter.Id,
            TimeEntryIds: [te.Id],
            ExpenseIds: [expense.Id],
            IssueDate: new DateOnly(2026, 12, 20)));
        Assert.Equal(HttpStatusCode.Created, rebillRes.StatusCode);
        var paidInvoice = (await rebillRes.Content.ReadFromJsonAsync<InvoiceDetailDto>())!;
        (await client.PostAsync($"/api/invoices/{paidInvoice.Id}/finalize", null)).EnsureSuccessStatusCode();

        // Simulate Paid status directly in DB (Phase 5 adds payment recording endpoints)
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Invoices
                .IgnoreQueryFilters()
                .Where(i => i.Id == paidInvoice.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(i => i.Status, InvoiceStatus.Paid));
        }

        // Voiding a Paid invoice must fail with 409 Conflict
        var voidPaidRes = await client.PostAsJsonAsync($"/api/invoices/{paidInvoice.Id}/void", new VoidInvoiceRequest("Try void paid"));
        Assert.Equal(HttpStatusCode.Conflict, voidPaidRes.StatusCode);
    }

    [Fact]
    public async Task Cross_tenant_finalize_void_and_pdf_return_404()
    {
        using var firmAClient = _factory.CreateBrowserClient();
        await RegisterFirmAsync(firmAClient, "Lifecycle Tenant A LLP");
        var matterA = await CreateMatterAsync(firmAClient, "Tenant A Matter");

        var createRes = await firmAClient.PostAsJsonAsync("/api/invoices", new CreateDraftInvoiceRequest(
            MatterId: matterA.Id,
            ManualLines: [new ManualInvoiceLineRequest("Retainer", 1m, 1000m)]));
        var invoiceA = (await createRes.Content.ReadFromJsonAsync<InvoiceDetailDto>())!;

        using var firmBClient = _factory.CreateBrowserClient();
        await RegisterFirmAsync(firmBClient, "Lifecycle Tenant B LLP");

        Assert.Equal(HttpStatusCode.NotFound, (await firmBClient.PostAsync($"/api/invoices/{invoiceA.Id}/finalize", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await firmBClient.PostAsJsonAsync($"/api/invoices/{invoiceA.Id}/void", new VoidInvoiceRequest("No"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await firmBClient.GetAsync($"/api/invoices/{invoiceA.Id}/pdf")).StatusCode);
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
            "Organization", null, null, $"Client for {title}", $"client-{Guid.NewGuid():N}@lifecycle.test", null, "123 Client Way", null));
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

    private static async Task<TimeEntryDto> CreateTimeEntryAsync(HttpClient client, Guid matterId, decimal hours, string description)
    {
        var res = await client.PostAsJsonAsync("/api/time-entries", new CreateTimeEntryRequest(
            MatterId: matterId,
            UserId: null,
            EntryDate: new DateOnly(2026, 12, 18),
            Hours: hours,
            Description: description,
            IsBillable: true));
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<TimeEntryDto>())!;
    }
}
