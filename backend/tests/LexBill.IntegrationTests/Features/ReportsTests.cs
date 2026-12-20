using System.Net;
using System.Net.Http.Json;
using LexBill.Api.Features.Auth;
using LexBill.Api.Features.Contacts;
using LexBill.Api.Features.Expenses;
using LexBill.Api.Features.FirmSettings;
using LexBill.Api.Features.Invoices;
using LexBill.Api.Features.Leads;
using LexBill.Api.Features.Matters;
using LexBill.Api.Features.Payments;
using LexBill.Api.Features.Rates;
using LexBill.Api.Features.Reports;
using LexBill.Api.Features.TimeEntries;
using LexBill.Api.Persistence;
using LexBill.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LexBill.IntegrationTests.Features;

[Collection(PostgresCollection.Name)]
public sealed class ReportsTests(PostgresFixture postgres) : IAsyncLifetime
{
    private LexBillWebAppFactory _factory = null!;

    public async Task InitializeAsync()
    {
        _factory = new LexBillWebAppFactory(postgres.ConnectionString);
        await _factory.EnsureMigratedAsync();
    }

    public Task DisposeAsync() => _factory.DisposeAsync().AsTask();

    [Fact]
    public async Task Dashboard_wip_ar_aging_billed_vs_collected_and_lead_funnel_return_accurate_figures()
    {
        using var client = _factory.CreateBrowserClient();
        var admin = await RegisterFirmAsync(client, "Reports Accuracy LLP");

        var contact = await CreateContactAsync(client, "Northstar Logistics");
        var matter = await CreateMatterAsync(client, contact.Id, "Fleet Contract", admin.Id);

        // Set a $300/hr firm default rate card so 2.0h = $600
        var rateRes = await client.PostAsJsonAsync("/api/rates", new UpsertRateCardRequest(
            MatterId: null,
            UserId: null,
            HourlyRate: 300m,
            EffectiveFrom: new DateOnly(2026, 1, 1),
            EffectiveTo: null,
            Notes: "Firm default"));
        rateRes.EnsureSuccessStatusCode();

        // 1. Unbilled WIP: 2.0h @ $300 = $600 billable time + $125 billable expense + $50 non-billable expense (excluded)
        var timeRes = await client.PostAsJsonAsync("/api/time-entries", new CreateTimeEntryRequest(
            MatterId: matter.Id,
            UserId: admin.Id,
            EntryDate: new DateOnly(2026, 12, 18),
            Hours: 2.0m,
            Description: "Contract review",
            IsBillable: true));
        timeRes.EnsureSuccessStatusCode();

        var billableExpRes = await client.PostAsJsonAsync("/api/expenses", new CreateExpenseRequest(
            MatterId: matter.Id,
            ExpenseDate: new DateOnly(2026, 12, 18),
            Category: "Filing Fee",
            Description: "Court filing",
            Amount: 125m,
            IsBillable: true));
        billableExpRes.EnsureSuccessStatusCode();

        var nonBillableExpRes = await client.PostAsJsonAsync("/api/expenses", new CreateExpenseRequest(
            MatterId: matter.Id,
            ExpenseDate: new DateOnly(2026, 12, 18),
            Category: "Internal",
            Description: "Internal lunch",
            Amount: 50m,
            IsBillable: false));
        nonBillableExpRes.EnsureSuccessStatusCode();

        // 2. Five invoices spanning all A/R aging buckets relative to asOf = 2026-12-21
        var asOf = new DateOnly(2026, 12, 21);
        var invCurrent = await CreateAndFinalizeInvoiceAsync(client, matter.Id, 100m, "Current Inv", new DateOnly(2026, 12, 1), asOf.AddDays(5));
        var inv1To30 = await CreateAndFinalizeInvoiceAsync(client, matter.Id, 200m, "1-30 Inv", new DateOnly(2026, 11, 15), asOf.AddDays(-15));
        var inv31To60 = await CreateAndFinalizeInvoiceAsync(client, matter.Id, 300m, "31-60 Inv", new DateOnly(2026, 10, 15), asOf.AddDays(-45));
        var inv61To90 = await CreateAndFinalizeInvoiceAsync(client, matter.Id, 400m, "61-90 Inv", new DateOnly(2026, 9, 15), asOf.AddDays(-75));
        var inv90Plus = await CreateAndFinalizeInvoiceAsync(client, matter.Id, 500m, "90+ Inv", new DateOnly(2026, 8, 1), asOf.AddDays(-100));

        // Pay $50 toward inv1To30 in current month (Dec 2026) -> remaining $150 in 1-30 bucket, $50 Collected MTD
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var payRes = await client.PostAsJsonAsync("/api/payments", new CreatePaymentRequest(
            ClientContactId: contact.Id,
            PaymentDate: today,
            Amount: 50m,
            Method: "BankTransfer",
            Allocations: [new PaymentAllocationItemRequest(inv1To30.Id, 50m)]));
        payRes.EnsureSuccessStatusCode();

        // 3. Leads in pipeline
        var stages = (await client.GetFromJsonAsync<List<LeadStageDto>>("/api/firm/lead-stages"))!;
        var firstStage = stages.First(s => !s.IsWon && !s.IsLost);
        var wonStage = stages.First(s => s.IsWon);

        var lead1Res = await client.PostAsJsonAsync("/api/leads", new UpsertLeadRequest(
            Title: "Series A Advisory",
            ContactId: contact.Id,
            LeadStageId: firstStage.Id,
            AssignedAttorneyId: admin.Id,
            EstimatedValue: 15000m,
            Source: "Referral",
            Description: null));
        lead1Res.EnsureSuccessStatusCode();

        var lead2Res = await client.PostAsJsonAsync("/api/leads", new UpsertLeadRequest(
            Title: "Won Deal",
            ContactId: contact.Id,
            LeadStageId: wonStage.Id,
            AssignedAttorneyId: admin.Id,
            EstimatedValue: 8000m,
            Source: "Website",
            Description: null));
        lead2Res.EnsureSuccessStatusCode();

        // Verify Dashboard KPIs
        var dashboard = (await client.GetFromJsonAsync<DashboardKpisDto>("/api/reports/dashboard"))!;
        Assert.False(dashboard.IsScopedToAttorney);
        Assert.Equal(725m, dashboard.UnbilledWipTotal); // 600 + 125
        Assert.Equal(1450m, dashboard.OutstandingArTotal); // 100 + 150 + 300 + 400 + 500
        Assert.Equal(50m, dashboard.CollectedMtd);
        Assert.Equal(1, dashboard.ActiveMatters);
        Assert.Equal(1, dashboard.ActiveLeads);

        // Verify WIP Report
        var wip = (await client.GetFromJsonAsync<WipReportDto>("/api/reports/wip"))!;
        Assert.Equal(2.0m, wip.TotalTimeHours);
        Assert.Equal(600m, wip.TotalTimeAmount);
        Assert.Equal(125m, wip.TotalExpenseAmount);
        Assert.Equal(725m, wip.GrandTotal);
        Assert.Single(wip.ByMatter);
        Assert.Single(wip.ByAttorney);
        Assert.Equal(725m, wip.ByMatter[0].TotalWip);
        Assert.Equal(725m, wip.ByAttorney[0].TotalWip);

        // Verify A/R Aging Report
        var aging = (await client.GetFromJsonAsync<ArAgingReportDto>($"/api/reports/ar-aging?asOf={asOf:yyyy-MM-dd}"))!;
        Assert.Equal(100m, aging.Summary.Current);
        Assert.Equal(150m, aging.Summary.Days1To30);
        Assert.Equal(300m, aging.Summary.Days31To60);
        Assert.Equal(400m, aging.Summary.Days61To90);
        Assert.Equal(500m, aging.Summary.Days90Plus);
        Assert.Equal(1450m, aging.Summary.Total);
        Assert.Equal(5, aging.Invoices.Count);

        // Verify Billed vs. Collected (12 months)
        var bvc = (await client.GetFromJsonAsync<BilledVsCollectedReportDto>("/api/reports/billed-vs-collected?months=12"))!;
        Assert.Equal(12, bvc.Series.Count);
        Assert.Equal(50m, bvc.TotalCollected);
        Assert.True(bvc.TotalBilled >= 1500m);

        // Verify Lead Funnel
        var funnel = (await client.GetFromJsonAsync<LeadFunnelReportDto>("/api/reports/lead-funnel"))!;
        Assert.Equal(2, funnel.TotalLeads);
        Assert.Equal(1, funnel.ActiveLeads);
        Assert.Equal(1, funnel.WonLeads);
        Assert.Equal(0, funnel.LostLeads);
        Assert.Equal(23000m, funnel.TotalEstimatedValue);
        Assert.Contains(funnel.Stages, s => s.StageId == firstStage.Id && s.LeadCount == 1 && s.EstimatedValue == 15000m);
        Assert.Contains(funnel.Stages, s => s.StageId == wonStage.Id && s.LeadCount == 1 && s.EstimatedValue == 8000m);
    }

    [Fact]
    public async Task Attorney_is_scoped_to_own_matters_and_staff_receives_403_forbidden()
    {
        using var adminClient = _factory.CreateBrowserClient();
        var admin = await RegisterFirmAsync(adminClient, "Scoped Reports LLP");

        var attorneyEmail = $"atty-{Guid.NewGuid():N}@lexbill.test";
        var attyCreateRes = await adminClient.PostAsJsonAsync("/api/firm/users", new CreateFirmUserRequest(
            "Elena Attorney", attorneyEmail, "Password123", "Attorney"));
        attyCreateRes.EnsureSuccessStatusCode();
        var attorney = (await attyCreateRes.Content.ReadFromJsonAsync<FirmUserDto>())!;

        var staffEmail = $"staff-{Guid.NewGuid():N}@lexbill.test";
        var staffCreateRes = await adminClient.PostAsJsonAsync("/api/firm/users", new CreateFirmUserRequest(
            "Sam Staff", staffEmail, "Password123", "Staff"));
        staffCreateRes.EnsureSuccessStatusCode();

        var contact = await CreateContactAsync(adminClient, "Shared Client LLC");
        var adminMatter = await CreateMatterAsync(adminClient, contact.Id, "Admin Matter", admin.Id);
        var attyMatter = await CreateMatterAsync(adminClient, contact.Id, "Attorney Matter", attorney.Id);

        // WIP on both matters
        await adminClient.PostAsJsonAsync("/api/expenses", new CreateExpenseRequest(
            adminMatter.Id, new DateOnly(2026, 12, 18), "Filing", "Admin expense", 400m, true));
        await adminClient.PostAsJsonAsync("/api/expenses", new CreateExpenseRequest(
            attyMatter.Id, new DateOnly(2026, 12, 18), "Filing", "Attorney expense", 150m, true));

        // Open invoices on both matters
        await CreateAndFinalizeInvoiceAsync(adminClient, adminMatter.Id, 1000m, "Admin Inv", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));
        await CreateAndFinalizeInvoiceAsync(adminClient, attyMatter.Id, 250m, "Attorney Inv", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));

        // Attorney sees ONLY their own matter's figures
        using var attyClient = _factory.CreateBrowserClient();
        var attyLogin = await attyClient.PostAsJsonAsync("/api/auth/login", new LoginRequest(attorneyEmail, "Password123"));
        attyLogin.EnsureSuccessStatusCode();

        var attyDashboard = (await attyClient.GetFromJsonAsync<DashboardKpisDto>("/api/reports/dashboard"))!;
        Assert.True(attyDashboard.IsScopedToAttorney);
        Assert.Equal(150m, attyDashboard.UnbilledWipTotal);
        Assert.Equal(250m, attyDashboard.OutstandingArTotal);
        Assert.Equal(1, attyDashboard.ActiveMatters);

        var attyWip = (await attyClient.GetFromJsonAsync<WipReportDto>("/api/reports/wip"))!;
        Assert.True(attyWip.IsScopedToAttorney);
        Assert.Equal(150m, attyWip.GrandTotal);
        Assert.Single(attyWip.ByMatter);
        Assert.Equal(attyMatter.Id, attyWip.ByMatter[0].MatterId);

        var attyAging = (await attyClient.GetFromJsonAsync<ArAgingReportDto>("/api/reports/ar-aging?asOf=2026-12-21"))!;
        Assert.True(attyAging.IsScopedToAttorney);
        Assert.Equal(250m, attyAging.Summary.Total);
        Assert.Single(attyAging.Invoices);

        // Staff receives 403 Forbidden on every report endpoint
        using var staffClient = _factory.CreateBrowserClient();
        var staffLogin = await staffClient.PostAsJsonAsync("/api/auth/login", new LoginRequest(staffEmail, "Password123"));
        staffLogin.EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.GetAsync("/api/reports/dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.GetAsync("/api/reports/wip")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.GetAsync("/api/reports/ar-aging")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.GetAsync("/api/reports/billed-vs-collected")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.GetAsync("/api/reports/lead-funnel")).StatusCode);
    }

    private async Task<AuthUserResponse> RegisterFirmAsync(HttpClient client, string firmName)
    {
        var email = $"admin-{Guid.NewGuid():N}@lexbill.test";
        var res = await client.PostAsJsonAsync("/api/auth/register-firm", new RegisterFirmRequest(
            FirmName: firmName,
            FullName: "Firm Admin",
            Email: email,
            Password: "Password123"));
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<AuthUserResponse>())!;
    }

    private static async Task<ContactDto> CreateContactAsync(HttpClient client, string name)
    {
        var res = await client.PostAsJsonAsync("/api/contacts", new UpsertContactRequest(
            "Organization", null, null, name, $"{Guid.NewGuid():N}@client.test", null, null, null));
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<ContactDto>())!;
    }

    private static async Task<MatterDetailDto> CreateMatterAsync(
        HttpClient client,
        Guid clientContactId,
        string title,
        Guid? responsibleAttorneyId = null)
    {
        var res = await client.PostAsJsonAsync("/api/matters", new UpsertMatterRequest(
            title, null, clientContactId, responsibleAttorneyId, null, "Open", "Hourly", null, null, new DateOnly(2026, 12, 1), null));
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<MatterDetailDto>())!;
    }

    private static async Task<InvoiceDetailDto> CreateAndFinalizeInvoiceAsync(
        HttpClient client,
        Guid matterId,
        decimal amount,
        string description,
        DateOnly issueDate,
        DateOnly dueDate)
    {
        var draftRes = await client.PostAsJsonAsync("/api/invoices", new CreateDraftInvoiceRequest(
            MatterId: matterId,
            ManualLines: [new ManualInvoiceLineRequest(description, 1m, amount)],
            IssueDate: issueDate,
            DueDate: dueDate,
            TaxPercent: 0m));
        draftRes.EnsureSuccessStatusCode();
        var draft = (await draftRes.Content.ReadFromJsonAsync<InvoiceDetailDto>())!;

        var finRes = await client.PostAsync($"/api/invoices/{draft.Id}/finalize", null);
        finRes.EnsureSuccessStatusCode();
        return (await finRes.Content.ReadFromJsonAsync<InvoiceDetailDto>())!;
    }
}
