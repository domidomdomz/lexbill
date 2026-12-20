using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LexBill.Api.Features.Audit;
using LexBill.Api.Features.Auth;
using LexBill.Api.Features.Contacts;
using LexBill.Api.Features.FirmSettings;
using LexBill.Api.Features.Invoices;
using LexBill.Api.Features.Matters;
using LexBill.Api.Features.Payments;
using LexBill.Api.Features.Rates;
using LexBill.Api.Features.TimeEntries;
using LexBill.IntegrationTests.Infrastructure;

namespace LexBill.IntegrationTests.Features;

[Collection(PostgresCollection.Name)]
public sealed class AuditTests(PostgresFixture postgres) : IAsyncLifetime
{
    private LexBillWebAppFactory _factory = null!;

    public async Task InitializeAsync()
    {
        _factory = new LexBillWebAppFactory(postgres.ConnectionString);
        await _factory.EnsureMigratedAsync();
    }

    public Task DisposeAsync() => _factory.DisposeAsync().AsTask();

    [Fact]
    public async Task Key_state_changes_write_structured_audit_entries_and_support_filtering()
    {
        using var client = _factory.CreateBrowserClient();
        var admin = await RegisterFirmAsync(client, "Audit Trail LLP");

        // 1. FirmSettings update
        var settingsRes = await client.PutAsJsonAsync("/api/firm/settings", new UpdateFirmSettingsRequest(
            Name: "Audit Trail LLP Updated",
            Address: "100 Main St",
            TaxId: "TAX-123",
            AccentColorHex: "#1E3A5F",
            CurrencyCode: "USD",
            TaxLabel: "Sales Tax",
            TaxPercent: 0m,
            TimeIncrementHours: 0.10m,
            InvoicePrefix: "INV-",
            PaymentTermsDays: 30,
            PaymentInstructions: "Wire transfer"));
        settingsRes.EnsureSuccessStatusCode();

        // 2. Contact + Conflict Check
        var contact = await CreateContactAsync(client, "Meridian Holdings");
        var conflictRes = await client.GetAsync("/api/conflicts/search?q=Meridian");
        conflictRes.EnsureSuccessStatusCode();

        // 3. Matter create & update
        var matter = await CreateMatterAsync(client, contact.Id, "Series A Financing", admin.Id);
        var matterUpdateRes = await client.PutAsJsonAsync($"/api/matters/{matter.Id}", new UpsertMatterRequest(
            Title: "Series A Financing (Amended)",
            Description: "Updated description",
            ClientContactId: contact.Id,
            ResponsibleAttorneyId: admin.Id,
            PracticeAreaId: null,
            Status: "Open",
            BillingArrangement: "Hourly",
            FlatFeeAmount: null,
            RetainerTarget: null,
            OpenedDate: null,
            ClosedDate: null));
        matterUpdateRes.EnsureSuccessStatusCode();

        // 4. Rate card + TimeEntry
        var rateRes = await client.PostAsJsonAsync("/api/rates", new UpsertRateCardRequest(
            MatterId: null,
            UserId: null,
            HourlyRate: 250m,
            EffectiveFrom: new DateOnly(2026, 1, 1),
            EffectiveTo: null,
            Notes: "Default rate"));
        rateRes.EnsureSuccessStatusCode();

        var timeRes = await client.PostAsJsonAsync("/api/time-entries", new CreateTimeEntryRequest(
            MatterId: matter.Id,
            UserId: admin.Id,
            EntryDate: new DateOnly(2026, 12, 19),
            Hours: 2.0m,
            Description: "Draft term sheet",
            IsBillable: true));
        timeRes.EnsureSuccessStatusCode();
        var timeEntry = await timeRes.Content.ReadFromJsonAsync<TimeEntryDto>();
        Assert.NotNull(timeEntry);

        // 5. Invoice draft + finalize
        var invRes = await client.PostAsJsonAsync("/api/invoices", new CreateDraftInvoiceRequest(
            MatterId: matter.Id,
            TimeEntryIds: [timeEntry.Id],
            ExpenseIds: [],
            ManualLines: null,
            IssueDate: new DateOnly(2026, 12, 20),
            DueDate: new DateOnly(2027, 1, 19),
            DiscountAmount: 0m,
            TaxPercent: 0m,
            Notes: null));
        invRes.EnsureSuccessStatusCode();
        var invoice = await invRes.Content.ReadFromJsonAsync<InvoiceDetailDto>();
        Assert.NotNull(invoice);

        var finalizeRes = await client.PostAsync($"/api/invoices/{invoice.Id}/finalize", null);
        finalizeRes.EnsureSuccessStatusCode();

        // 6. Payment recorded + allocation reversed
        var payRes = await client.PostAsJsonAsync("/api/payments", new CreatePaymentRequest(
            ClientContactId: contact.Id,
            PaymentDate: new DateOnly(2026, 12, 20),
            Amount: 500m,
            Method: "BankTransfer",
            Reference: "WIRE-9001",
            Notes: "Full payment",
            Allocations: [new PaymentAllocationItemRequest(invoice.Id, 500m)]));
        payRes.EnsureSuccessStatusCode();
        var payment = await payRes.Content.ReadFromJsonAsync<PaymentDto>();
        Assert.NotNull(payment);
        var allocationId = payment.Allocations[0].Id;

        var reverseRes = await client.PostAsJsonAsync(
            $"/api/payments/{payment.Id}/allocations/{allocationId}/reverse",
            new ReverseAllocationRequest("Duplicate wire"));
        reverseRes.EnsureSuccessStatusCode();

        // Fetch full audit log
        var auditRes = await client.GetAsync("/api/audit?pageSize=50");
        Assert.Equal(HttpStatusCode.OK, auditRes.StatusCode);
        var auditPage = await auditRes.Content.ReadFromJsonAsync<PagedAuditEntriesResponse>();
        Assert.NotNull(auditPage);

        var actions = auditPage.Items.Select(x => x.Action).ToHashSet(StringComparer.Ordinal);
        Assert.Contains("firm_settings.updated", actions);
        Assert.Contains("ConflictCheck.Searched", actions);
        Assert.Contains("matter.created", actions);
        Assert.Contains("matter.updated", actions);
        Assert.Contains("time_entry.created", actions);
        Assert.Contains("invoice.draft_created", actions);
        Assert.Contains("invoice.finalized", actions);
        Assert.Contains("payment.recorded", actions);
        Assert.Contains("payment.allocation_reversed", actions);

        // Verify structured metadata & actor fields on payment.recorded
        var paymentAudit = auditPage.Items.Single(x => x.Action == "payment.recorded");
        Assert.Equal(admin.Id, paymentAudit.ActorUserId);
        Assert.Equal(admin.FullName, paymentAudit.ActorName);
        Assert.Equal(admin.Email, paymentAudit.ActorEmail);
        Assert.Equal("FirmAdmin", paymentAudit.ActorRole);
        Assert.Equal("Payment", paymentAudit.EntityType);
        Assert.Equal(payment.Id, paymentAudit.EntityId);
        Assert.False(string.IsNullOrWhiteSpace(paymentAudit.MetadataJson));
        using (var doc = JsonDocument.Parse(paymentAudit.MetadataJson!))
        {
            Assert.Equal(500m, doc.RootElement.GetProperty("amount").GetDecimal());
        }

        // Filter by entityType + entityId
        var invoiceAuditRes = await client.GetAsync($"/api/audit?entityType=Invoice&entityId={invoice.Id}");
        Assert.Equal(HttpStatusCode.OK, invoiceAuditRes.StatusCode);
        var invoiceAudit = await invoiceAuditRes.Content.ReadFromJsonAsync<PagedAuditEntriesResponse>();
        Assert.NotNull(invoiceAudit);
        Assert.Equal(2, invoiceAudit.TotalCount);
        Assert.All(invoiceAudit.Items, item =>
        {
            Assert.Equal("Invoice", item.EntityType);
            Assert.Equal(invoice.Id, item.EntityId);
        });

        // Filter by action substring
        var matterActionRes = await client.GetAsync("/api/audit?action=matter.");
        Assert.Equal(HttpStatusCode.OK, matterActionRes.StatusCode);
        var matterActions = await matterActionRes.Content.ReadFromJsonAsync<PagedAuditEntriesResponse>();
        Assert.NotNull(matterActions);
        Assert.Equal(2, matterActions.TotalCount);

        // Filter by free-text q matching metadata / action
        var searchRes = await client.GetAsync("/api/audit?q=Meridian");
        Assert.Equal(HttpStatusCode.OK, searchRes.StatusCode);
        var searchPage = await searchRes.Content.ReadFromJsonAsync<PagedAuditEntriesResponse>();
        Assert.NotNull(searchPage);
        Assert.Contains(searchPage.Items, x => x.Action == "ConflictCheck.Searched");

        // Invalid date range returns 400
        var invalidRangeRes = await client.GetAsync("/api/audit?from=2026-12-31T00:00:00Z&to=2026-12-01T00:00:00Z");
        Assert.Equal(HttpStatusCode.BadRequest, invalidRangeRes.StatusCode);
    }

    [Fact]
    public async Task Audit_endpoint_is_admin_only()
    {
        using var unauthClient = _factory.CreateBrowserClient();
        var unauthRes = await unauthClient.GetAsync("/api/audit");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthRes.StatusCode);

        using var adminClient = _factory.CreateBrowserClient();
        await RegisterFirmAsync(adminClient, "Audit RBAC LLP");

        foreach (var role in new[] { "Attorney", "Billing", "Staff" })
        {
            var email = $"{role.ToLowerInvariant()}-{Guid.NewGuid():N}@lexbill.test";
            var createRes = await adminClient.PostAsJsonAsync("/api/firm/users", new CreateFirmUserRequest(
                FullName: $"{role} User",
                Email: email,
                Password: "Password123",
                Role: role));
            createRes.EnsureSuccessStatusCode();

            using var memberClient = _factory.CreateBrowserClient();
            var loginRes = await memberClient.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "Password123"));
            loginRes.EnsureSuccessStatusCode();

            var auditRes = await memberClient.GetAsync("/api/audit");
            Assert.Equal(HttpStatusCode.Forbidden, auditRes.StatusCode);
        }
    }

    [Fact]
    public async Task Audit_entries_are_strictly_tenant_scoped()
    {
        using var firmAClient = _factory.CreateBrowserClient();
        var adminA = await RegisterFirmAsync(firmAClient, "Tenant A Audit LLP");
        var contactA = await CreateContactAsync(firmAClient, "Secret Client A");
        var matterA = await CreateMatterAsync(firmAClient, contactA.Id, "Confidential Merger A", adminA.Id);

        using var firmBClient = _factory.CreateBrowserClient();
        await RegisterFirmAsync(firmBClient, "Tenant B Audit LLP");

        // Firm B queries all audit entries and specifically tries Firm A's matterId & actorUserId
        var firmBAuditRes = await firmBClient.GetAsync("/api/audit?pageSize=50");
        Assert.Equal(HttpStatusCode.OK, firmBAuditRes.StatusCode);
        var firmBAudit = await firmBAuditRes.Content.ReadFromJsonAsync<PagedAuditEntriesResponse>();
        Assert.NotNull(firmBAudit);
        Assert.DoesNotContain(firmBAudit.Items, e => e.EntityId == matterA.Id);
        Assert.DoesNotContain(firmBAudit.Items, e => e.ActorUserId == adminA.Id);

        var crossTenantFilterRes = await firmBClient.GetAsync($"/api/audit?entityId={matterA.Id}");
        Assert.Equal(HttpStatusCode.OK, crossTenantFilterRes.StatusCode);
        var crossTenantPage = await crossTenantFilterRes.Content.ReadFromJsonAsync<PagedAuditEntriesResponse>();
        Assert.NotNull(crossTenantPage);
        Assert.Empty(crossTenantPage.Items);
    }

    private static async Task<AuthUserResponse> RegisterFirmAsync(HttpClient client, string firmName)
    {
        var slug = Guid.NewGuid().ToString("N")[..8];
        var res = await client.PostAsJsonAsync("/api/auth/register-firm", new RegisterFirmRequest(
            FirmName: firmName,
            FullName: "Admin User",
            Email: $"admin-{slug}@lexbill.test",
            Password: "Password123"));
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var profile = await res.Content.ReadFromJsonAsync<AuthUserResponse>();
        Assert.NotNull(profile);
        return profile;
    }

    private static async Task<ContactDto> CreateContactAsync(HttpClient client, string orgName)
    {
        var res = await client.PostAsJsonAsync("/api/contacts", new UpsertContactRequest(
            Type: "Organization",
            FirstName: null,
            LastName: null,
            OrganizationName: orgName,
            Email: $"billing@{Guid.NewGuid():N}.test",
            Phone: null,
            Address: null,
            Notes: null));
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var contact = await res.Content.ReadFromJsonAsync<ContactDto>();
        Assert.NotNull(contact);
        return contact;
    }

    private static async Task<MatterDetailDto> CreateMatterAsync(
        HttpClient client,
        Guid clientContactId,
        string title,
        Guid attorneyId)
    {
        var res = await client.PostAsJsonAsync("/api/matters", new UpsertMatterRequest(
            Title: title,
            Description: null,
            ClientContactId: clientContactId,
            ResponsibleAttorneyId: attorneyId,
            PracticeAreaId: null,
            Status: "Open",
            BillingArrangement: "Hourly",
            FlatFeeAmount: null,
            RetainerTarget: null,
            OpenedDate: null,
            ClosedDate: null));
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var matter = await res.Content.ReadFromJsonAsync<MatterDetailDto>();
        Assert.NotNull(matter);
        return matter;
    }
}
