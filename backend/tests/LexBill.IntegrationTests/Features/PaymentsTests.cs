using System.Net;
using System.Net.Http.Json;
using LexBill.Api.Common.Payments;
using LexBill.Api.Features.Auth;
using LexBill.Api.Features.ClientPortal;
using LexBill.Api.Features.Contacts;
using LexBill.Api.Features.FirmSettings;
using LexBill.Api.Features.Invoices;
using LexBill.Api.Features.Matters;
using LexBill.Api.Features.Payments;
using LexBill.Api.Persistence;
using LexBill.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LexBill.IntegrationTests.Features;

[Collection(PostgresCollection.Name)]
public sealed class PaymentsTests(PostgresFixture postgres) : IAsyncLifetime
{
    private LexBillWebAppFactory _factory = null!;

    public async Task InitializeAsync()
    {
        _factory = new LexBillWebAppFactory(postgres.ConnectionString);
        await _factory.EnsureMigratedAsync();
    }

    public Task DisposeAsync() => _factory.DisposeAsync().AsTask();

    [Fact]
    public async Task Multi_invoice_allocation_updates_statuses_and_public_portal_balances_atomically()
    {
        using var client = _factory.CreateBrowserClient();
        await RegisterFirmAsync(client, "Payments Multi LLP");

        var contact = await CreateContactAsync(client, "Acme Corp");
        var matter = await CreateMatterAsync(client, contact.Id, "Corporate Retainer");

        // Two sent invoices: $500 and $300
        var inv1 = await CreateAndSendInvoiceAsync(client, matter.Id, 500m, "Phase 1 Retainer");
        var inv2 = await CreateAndSendInvoiceAsync(client, matter.Id, 300m, "Phase 2 Filing");

        Assert.Equal("Sent", inv1.Status);
        Assert.Equal("Sent", inv2.Status);

        // Open invoices endpoint should list both with full remaining balance
        var openRes = await client.GetAsync($"/api/payments/open-invoices?clientContactId={contact.Id}");
        Assert.Equal(HttpStatusCode.OK, openRes.StatusCode);
        var openInvoices = (await openRes.Content.ReadFromJsonAsync<List<OpenInvoiceForPaymentDto>>())!;
        Assert.Equal(2, openInvoices.Count);

        // Record a $650 payment allocated $500 to inv1 (Paid) and $150 to inv2 (PartiallyPaid)
        var createRes = await client.PostAsJsonAsync("/api/payments", new CreatePaymentRequest(
            ClientContactId: contact.Id,
            PaymentDate: new DateOnly(2026, 12, 20),
            Amount: 650m,
            Method: "BankTransfer",
            Reference: "WIRE-2026-001",
            Notes: "Split across two invoices",
            Allocations:
            [
                new PaymentAllocationItemRequest(inv1.Id, 500m),
                new PaymentAllocationItemRequest(inv2.Id, 150m),
            ]));

        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var payment = (await createRes.Content.ReadFromJsonAsync<PaymentDto>())!;
        Assert.Equal(650m, payment.Amount);
        Assert.Equal(650m, payment.AllocatedAmount);
        Assert.Equal(0m, payment.UnallocatedAmount);
        Assert.Equal(2, payment.Allocations.Count);

        var updatedInv1 = (await client.GetFromJsonAsync<InvoiceDetailDto>($"/api/invoices/{inv1.Id}"))!;
        var updatedInv2 = (await client.GetFromJsonAsync<InvoiceDetailDto>($"/api/invoices/{inv2.Id}"))!;
        Assert.Equal("Paid", updatedInv1.Status);
        Assert.Equal("PartiallyPaid", updatedInv2.Status);

        // Public client portal should reflect exact AmountPaid and BalanceDue for PartiallyPaid invoice
        var publicInv2 = (await client.GetFromJsonAsync<PublicInvoiceDto>($"/api/public/invoices/{inv2.PublicToken}"))!;
        Assert.Equal("PartiallyPaid", publicInv2.Status);
        Assert.Equal(150m, publicInv2.AmountPaid);
        Assert.Equal(150m, publicInv2.BalanceDue);
    }

    [Fact]
    public async Task Over_allocation_exceeding_invoice_or_payment_balance_returns_409_conflict()
    {
        using var client = _factory.CreateBrowserClient();
        await RegisterFirmAsync(client, "OverAlloc LLP");

        var contact = await CreateContactAsync(client, "Beacon LLC");
        var matter = await CreateMatterAsync(client, contact.Id, "Trademark Matter");
        var inv = await CreateAndSendInvoiceAsync(client, matter.Id, 400m, "Trademark Filing");

        // 1. Allocation exceeding invoice remaining balance ($450 > $400) -> 409
        var exceedInvoiceRes = await client.PostAsJsonAsync("/api/payments", new CreatePaymentRequest(
            ClientContactId: contact.Id,
            PaymentDate: new DateOnly(2026, 12, 20),
            Amount: 500m,
            Method: "Check",
            Allocations: [new PaymentAllocationItemRequest(inv.Id, 450m)]));
        Assert.Equal(HttpStatusCode.Conflict, exceedInvoiceRes.StatusCode);

        // 2. Record unallocated $200 payment, then try to allocate $250 -> 409
        var createRes = await client.PostAsJsonAsync("/api/payments", new CreatePaymentRequest(
            ClientContactId: contact.Id,
            PaymentDate: new DateOnly(2026, 12, 20),
            Amount: 200m,
            Method: "Check"));
        createRes.EnsureSuccessStatusCode();
        var payment = (await createRes.Content.ReadFromJsonAsync<PaymentDto>())!;

        var exceedPaymentRes = await client.PostAsJsonAsync(
            $"/api/payments/{payment.Id}/allocations",
            new AllocatePaymentRequest([new PaymentAllocationItemRequest(inv.Id, 250m)]));
        Assert.Equal(HttpStatusCode.Conflict, exceedPaymentRes.StatusCode);

        // Invoice should still be Sent
        var reloadedInv = (await client.GetFromJsonAsync<InvoiceDetailDto>($"/api/invoices/{inv.Id}"))!;
        Assert.Equal("Sent", reloadedInv.Status);
    }

    [Fact]
    public async Task Reversal_restores_balance_and_unblocks_voiding_invoice()
    {
        using var client = _factory.CreateBrowserClient();
        await RegisterFirmAsync(client, "Void Block LLP");

        var contact = await CreateContactAsync(client, "Crestwood Inc");
        var matter = await CreateMatterAsync(client, contact.Id, "Contract Review");
        var inv = await CreateAndSendInvoiceAsync(client, matter.Id, 300m, "MSA Review");

        var createRes = await client.PostAsJsonAsync("/api/payments", new CreatePaymentRequest(
            ClientContactId: contact.Id,
            PaymentDate: new DateOnly(2026, 12, 20),
            Amount: 300m,
            Method: "Card",
            Allocations: [new PaymentAllocationItemRequest(inv.Id, 300m)]));
        createRes.EnsureSuccessStatusCode();
        var payment = (await createRes.Content.ReadFromJsonAsync<PaymentDto>())!;
        var allocationId = payment.Allocations.Single().Id;

        // Voiding an invoice with an active payment allocation must be blocked with 409
        var voidBlockedRes = await client.PostAsJsonAsync($"/api/invoices/{inv.Id}/void", new VoidInvoiceRequest("Duplicate"));
        Assert.Equal(HttpStatusCode.Conflict, voidBlockedRes.StatusCode);

        // Reverse the allocation
        var reverseRes = await client.PostAsJsonAsync(
            $"/api/payments/{payment.Id}/allocations/{allocationId}/reverse",
            new ReverseAllocationRequest("Applied to wrong invoice"));
        Assert.Equal(HttpStatusCode.OK, reverseRes.StatusCode);
        var reversedPayment = (await reverseRes.Content.ReadFromJsonAsync<PaymentDto>())!;
        Assert.Equal(0m, reversedPayment.AllocatedAmount);
        Assert.Equal(300m, reversedPayment.UnallocatedAmount);
        Assert.NotNull(reversedPayment.Allocations.Single().ReversedAt);

        // Invoice status returns to Sent
        var restoredInv = (await client.GetFromJsonAsync<InvoiceDetailDto>($"/api/invoices/{inv.Id}"))!;
        Assert.Equal("Sent", restoredInv.Status);

        // Now voiding the invoice succeeds
        var voidOkRes = await client.PostAsJsonAsync($"/api/invoices/{inv.Id}/void", new VoidInvoiceRequest("Duplicate"));
        Assert.Equal(HttpStatusCode.OK, voidOkRes.StatusCode);
        var voidedInv = (await voidOkRes.Content.ReadFromJsonAsync<InvoiceDetailDto>())!;
        Assert.Equal("Void", voidedInv.Status);
    }

    [Fact]
    public async Task Stale_xmin_version_returns_409_conflict()
    {
        using var client = _factory.CreateBrowserClient();
        await RegisterFirmAsync(client, "Concurrency LLP");

        var contact = await CreateContactAsync(client, "Delta Co");
        var matter = await CreateMatterAsync(client, contact.Id, "Advisory");
        var inv = await CreateAndSendInvoiceAsync(client, matter.Id, 200m, "Advisory Fee");

        var createRes = await client.PostAsJsonAsync("/api/payments", new CreatePaymentRequest(
            ClientContactId: contact.Id,
            PaymentDate: new DateOnly(2026, 12, 20),
            Amount: 200m,
            Method: "Cash"));
        createRes.EnsureSuccessStatusCode();
        var payment = (await createRes.Content.ReadFromJsonAsync<PaymentDto>())!;

        // First allocation with current version succeeds and bumps xmin
        var okRes = await client.PostAsJsonAsync(
            $"/api/payments/{payment.Id}/allocations",
            new AllocatePaymentRequest([new PaymentAllocationItemRequest(inv.Id, 100m)], ExpectedVersion: payment.Version));
        Assert.Equal(HttpStatusCode.OK, okRes.StatusCode);

        // Second allocation using the stale version fails with 409
        var staleRes = await client.PostAsJsonAsync(
            $"/api/payments/{payment.Id}/allocations",
            new AllocatePaymentRequest([new PaymentAllocationItemRequest(inv.Id, 50m)], ExpectedVersion: payment.Version));
        Assert.Equal(HttpStatusCode.Conflict, staleRes.StatusCode);
    }

    [Fact]
    public async Task Cross_tenant_access_returns_404_and_attorney_role_returns_403()
    {
        using var firmA = _factory.CreateBrowserClient();
        using var firmB = _factory.CreateBrowserClient();
        await RegisterFirmAsync(firmA, "Tenant Alpha LLP", markAsDemo: false);
        await RegisterFirmAsync(firmB, "Tenant Beta LLP", markAsDemo: false);

        var contactA = await CreateContactAsync(firmA, "Alpha Client");
        var matterA = await CreateMatterAsync(firmA, contactA.Id, "Alpha Matter");
        var invA = await CreateAndFinalizeInvoiceAsync(firmA, matterA.Id, 250m, "Alpha Fee");

        var createRes = await firmA.PostAsJsonAsync("/api/payments", new CreatePaymentRequest(
            ClientContactId: contactA.Id,
            PaymentDate: new DateOnly(2026, 12, 20),
            Amount: 250m,
            Method: "BankTransfer",
            Allocations: [new PaymentAllocationItemRequest(invA.Id, 100m)]));
        createRes.EnsureSuccessStatusCode();
        var paymentA = (await createRes.Content.ReadFromJsonAsync<PaymentDto>())!;
        var allocationAId = paymentA.Allocations.Single().Id;

        // Tenant B cannot read, allocate, or reverse Tenant A's payment -> 404
        Assert.Equal(HttpStatusCode.NotFound, (await firmB.GetAsync($"/api/payments/{paymentA.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await firmB.PostAsJsonAsync(
            $"/api/payments/{paymentA.Id}/allocations",
            new AllocatePaymentRequest([new PaymentAllocationItemRequest(invA.Id, 50m)]))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await firmB.PostAsJsonAsync(
            $"/api/payments/{paymentA.Id}/allocations/{allocationAId}/reverse",
            new ReverseAllocationRequest("Cross-tenant"))).StatusCode);

        // Attorney in Firm A gets 403 Forbidden on /api/payments
        var attorneyEmail = $"atty-{Guid.NewGuid():N}@alpha.test";
        var createAttyRes = await firmA.PostAsJsonAsync("/api/firm/users", new CreateFirmUserRequest(
            FullName: "Jane Attorney",
            Email: attorneyEmail,
            Password: "Password123",
            Role: "Attorney"));
        createAttyRes.EnsureSuccessStatusCode();

        using var attyClient = _factory.CreateBrowserClient();
        var loginRes = await attyClient.PostAsJsonAsync("/api/auth/login", new LoginRequest(attorneyEmail, "Password123"));
        loginRes.EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Forbidden, (await attyClient.GetAsync("/api/payments")).StatusCode);
    }

    [Fact]
    public async Task Payment_provider_seam_resolves_manual_provider_in_v1()
    {
        using var scope = _factory.Services.CreateScope();
        var provider = scope.ServiceProvider.GetRequiredService<IPaymentProvider>();
        Assert.Equal("Manual", provider.ProviderName);
        Assert.False(provider.IsOnlineCheckoutEnabled);

        var intent = await provider.CreateCheckoutIntentAsync(
            new PaymentIntentRequest(Guid.NewGuid(), 100m, "USD"));
        Assert.False(intent.IsAvailable);
    }

    private async Task RegisterFirmAsync(HttpClient client, string firmName, bool markAsDemo = true)
    {
        var email = $"admin-{Guid.NewGuid():N}@lexbill.test";
        var res = await client.PostAsJsonAsync("/api/auth/register-firm", new RegisterFirmRequest(
            FirmName: firmName,
            FullName: "Firm Admin",
            Email: email,
            Password: "Password123"));
        res.EnsureSuccessStatusCode();

        if (markAsDemo)
        {
            // Mark firm as demo so POST /api/invoices/{id}/send routes to DemoOutboxEmailSender without SMTP.
            var auth = (await res.Content.ReadFromJsonAsync<AuthUserResponse>())!;
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Firms
                .Where(f => f.Id == auth.Firm.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(f => f.IsDemo, true));
        }
    }

    private static async Task<ContactDto> CreateContactAsync(HttpClient client, string name)
    {
        var res = await client.PostAsJsonAsync("/api/contacts", new UpsertContactRequest(
            "Organization", null, null, name, $"{Guid.NewGuid():N}@client.test", null, null, null));
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<ContactDto>())!;
    }

    private static async Task<MatterDetailDto> CreateMatterAsync(HttpClient client, Guid clientContactId, string title)
    {
        var res = await client.PostAsJsonAsync("/api/matters", new UpsertMatterRequest(
            title, null, clientContactId, null, null, "Open", "Hourly", null, null, new DateOnly(2026, 12, 1), null));
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<MatterDetailDto>())!;
    }

    private static async Task<InvoiceDetailDto> CreateAndFinalizeInvoiceAsync(
        HttpClient client,
        Guid matterId,
        decimal amount,
        string description)
    {
        var draftRes = await client.PostAsJsonAsync("/api/invoices", new CreateDraftInvoiceRequest(
            MatterId: matterId,
            ManualLines: [new ManualInvoiceLineRequest(description, 1m, amount)],
            IssueDate: new DateOnly(2026, 12, 15),
            DueDate: new DateOnly(2027, 1, 14),
            TaxPercent: 0m));
        draftRes.EnsureSuccessStatusCode();
        var draft = (await draftRes.Content.ReadFromJsonAsync<InvoiceDetailDto>())!;

        var finRes = await client.PostAsync($"/api/invoices/{draft.Id}/finalize", null);
        finRes.EnsureSuccessStatusCode();
        return (await finRes.Content.ReadFromJsonAsync<InvoiceDetailDto>())!;
    }

    private static async Task<InvoiceDetailDto> CreateAndSendInvoiceAsync(
        HttpClient client,
        Guid matterId,
        decimal amount,
        string description)
    {
        var finalized = await CreateAndFinalizeInvoiceAsync(client, matterId, amount, description);
        var sendRes = await client.PostAsJsonAsync($"/api/invoices/{finalized.Id}/send", new SendInvoiceRequest());
        sendRes.EnsureSuccessStatusCode();
        return (await client.GetFromJsonAsync<InvoiceDetailDto>($"/api/invoices/{finalized.Id}"))!;
    }
}
