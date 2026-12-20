using System.Net;
using System.Net.Http.Json;
using LexBill.Api.Features.Auth;
using LexBill.Api.Features.Contacts;
using LexBill.Api.Features.FirmSettings;
using LexBill.Api.Features.Leads;
using LexBill.Api.Features.Matters;
using LexBill.IntegrationTests.Infrastructure;

namespace LexBill.IntegrationTests.Features;

[Collection(PostgresCollection.Name)]
public sealed class MattersTests(PostgresFixture postgres) : IAsyncLifetime
{
    private LexBillWebAppFactory _factory = null!;

    public async Task InitializeAsync()
    {
        _factory = new LexBillWebAppFactory(postgres.ConnectionString);
        await _factory.EnsureMigratedAsync();
    }

    public Task DisposeAsync() => _factory.DisposeAsync().AsTask();

    [Fact]
    public async Task Sequential_per_firm_matter_numbering_and_billing_arrangements_work()
    {
        using var firmAClient = _factory.CreateBrowserClient();
        var adminA = await RegisterFirmAsync(firmAClient, "Matters Alpha LLP");

        var contactARes = await firmAClient.PostAsJsonAsync("/api/contacts", new UpsertContactRequest(
            "Organization", null, null, "Northstar Holdings", "legal@northstar.test", null, null, null));
        Assert.Equal(HttpStatusCode.Created, contactARes.StatusCode);
        var contactA = await contactARes.Content.ReadFromJsonAsync<ContactDto>();
        Assert.NotNull(contactA);

        var practiceAreas = await firmAClient.GetFromJsonAsync<List<PracticeAreaDto>>("/api/firm/practice-areas");
        Assert.NotNull(practiceAreas);
        var practiceAreaId = practiceAreas.FirstOrDefault()?.Id;

        // First matter in Firm A -> MAT-0001 (Hourly)
        var m1Res = await firmAClient.PostAsJsonAsync("/api/matters", new UpsertMatterRequest(
            Title: "Commercial Lease Negotiation",
            Description: "HQ office lease.",
            ClientContactId: contactA.Id,
            ResponsibleAttorneyId: adminA.Id,
            PracticeAreaId: practiceAreaId,
            Status: "Open",
            BillingArrangement: "Hourly",
            FlatFeeAmount: null,
            RetainerTarget: null,
            OpenedDate: new DateOnly(2026, 12, 1),
            ClosedDate: null));
        Assert.Equal(HttpStatusCode.Created, m1Res.StatusCode);
        var m1 = await m1Res.Content.ReadFromJsonAsync<MatterDetailDto>();
        Assert.NotNull(m1);
        Assert.Equal("MAT-0001", m1.Code);
        Assert.Equal("Hourly", m1.BillingArrangement);
        Assert.Equal("Open", m1.Status);

        // Second matter in Firm A -> MAT-0002 (FlatFee)
        var m2Res = await firmAClient.PostAsJsonAsync("/api/matters", new UpsertMatterRequest(
            Title: "Trademark Registration",
            Description: "USPTO filing.",
            ClientContactId: contactA.Id,
            ResponsibleAttorneyId: adminA.Id,
            PracticeAreaId: practiceAreaId,
            Status: "Open",
            BillingArrangement: "FlatFee",
            FlatFeeAmount: 3500m,
            RetainerTarget: null,
            OpenedDate: null,
            ClosedDate: null));
        Assert.Equal(HttpStatusCode.Created, m2Res.StatusCode);
        var m2 = await m2Res.Content.ReadFromJsonAsync<MatterDetailDto>();
        Assert.NotNull(m2);
        Assert.Equal("MAT-0002", m2.Code);
        Assert.Equal("FlatFee", m2.BillingArrangement);
        Assert.Equal(3500m, m2.FlatFeeAmount);

        // Update m2 to Retainer and Closed
        var updateRes = await firmAClient.PutAsJsonAsync($"/api/matters/{m2.Id}", new UpsertMatterRequest(
            Title: "Trademark Registration & Defense",
            Description: "Expanded to include opposition defense.",
            ClientContactId: contactA.Id,
            ResponsibleAttorneyId: adminA.Id,
            PracticeAreaId: practiceAreaId,
            Status: "Closed",
            BillingArrangement: "Retainer",
            FlatFeeAmount: null,
            RetainerTarget: 7500m,
            OpenedDate: m2.OpenedDate,
            ClosedDate: null));
        Assert.Equal(HttpStatusCode.OK, updateRes.StatusCode);
        var updated = await updateRes.Content.ReadFromJsonAsync<MatterDetailDto>();
        Assert.NotNull(updated);
        Assert.Equal("Retainer", updated.BillingArrangement);
        Assert.Equal(7500m, updated.RetainerTarget);
        Assert.Equal("Closed", updated.Status);
        Assert.NotNull(updated.ClosedDate);

        // Firm B independently starts at MAT-0001
        using var firmBClient = _factory.CreateBrowserClient();
        await RegisterFirmAsync(firmBClient, "Matters Beta LLP");

        var contactBRes = await firmBClient.PostAsJsonAsync("/api/contacts", new UpsertContactRequest(
            "Person", "Devon", "Cole", null, "devon@cole.test", null, null, null));
        Assert.Equal(HttpStatusCode.Created, contactBRes.StatusCode);
        var contactB = await contactBRes.Content.ReadFromJsonAsync<ContactDto>();
        Assert.NotNull(contactB);

        var mB1Res = await firmBClient.PostAsJsonAsync("/api/matters", new UpsertMatterRequest(
            Title: "Estate Plan",
            Description: null,
            ClientContactId: contactB.Id,
            ResponsibleAttorneyId: null,
            PracticeAreaId: null,
            Status: "Open",
            BillingArrangement: "FlatFee",
            FlatFeeAmount: 2000m,
            RetainerTarget: null,
            OpenedDate: null,
            ClosedDate: null));
        Assert.Equal(HttpStatusCode.Created, mB1Res.StatusCode);
        var mB1 = await mB1Res.Content.ReadFromJsonAsync<MatterDetailDto>();
        Assert.NotNull(mB1);
        Assert.Equal("MAT-0001", mB1.Code);
    }

    [Fact]
    public async Task Matter_party_crud_and_transactional_lead_conversion_work()
    {
        using var client = _factory.CreateBrowserClient();
        var admin = await RegisterFirmAsync(client, "Matters Conversion LLP");

        var stages = await client.GetFromJsonAsync<List<LeadStageDto>>("/api/firm/lead-stages");
        Assert.NotNull(stages);
        var openStage = stages.First(s => !s.IsWon && !s.IsLost);

        var contactRes = await client.PostAsJsonAsync("/api/contacts", new UpsertContactRequest(
            "Person", "Maya", "Lin", null, "maya@lin.test", null, null, null));
        Assert.Equal(HttpStatusCode.Created, contactRes.StatusCode);
        var contact = await contactRes.Content.ReadFromJsonAsync<ContactDto>();
        Assert.NotNull(contact);

        // Create lead
        var leadRes = await client.PostAsJsonAsync("/api/leads", new UpsertLeadRequest(
            Title: "Patent Licensing Dispute",
            LeadStageId: openStage.Id,
            ContactId: contact.Id,
            AssignedAttorneyId: admin.Id,
            EstimatedValue: 40000m,
            Source: "Referral",
            Description: "Initial conflict check cleared."));
        Assert.Equal(HttpStatusCode.Created, leadRes.StatusCode);
        var lead = await leadRes.Content.ReadFromJsonAsync<LeadDetailDto>();
        Assert.NotNull(lead);

        // Convert lead to matter
        var convertRes = await client.PostAsJsonAsync(
            $"/api/leads/{lead.Id}/convert",
            new ConvertLeadToMatterRequest(
                Title: null,
                Description: null,
                ClientContactId: null,
                ResponsibleAttorneyId: null,
                PracticeAreaId: null,
                BillingArrangement: "Retainer",
                FlatFeeAmount: null,
                RetainerTarget: 15000m,
                OpenedDate: null));
        Assert.Equal(HttpStatusCode.Created, convertRes.StatusCode);

        var matter = await convertRes.Content.ReadFromJsonAsync<MatterDetailDto>();
        Assert.NotNull(matter);
        Assert.Equal("MAT-0001", matter.Code);
        Assert.Equal("Patent Licensing Dispute", matter.Title);
        Assert.Equal(contact.Id, matter.ClientContactId);
        Assert.Equal(admin.Id, matter.ResponsibleAttorneyId);
        Assert.Equal("Retainer", matter.BillingArrangement);
        Assert.Equal(15000m, matter.RetainerTarget);

        // Verify lead moved to IsWon stage
        var updatedLead = await client.GetFromJsonAsync<LeadDetailDto>($"/api/leads/{lead.Id}");
        Assert.NotNull(updatedLead);
        Assert.True(updatedLead.IsWonStage);

        // MatterParty CRUD
        var addPartyRes = await client.PostAsJsonAsync(
            $"/api/matters/{matter.Id}/parties",
            new UpsertMatterPartyRequest(null, "Vanguard Patents LLC", "OpposingParty", "Patent holder"));
        Assert.Equal(HttpStatusCode.Created, addPartyRes.StatusCode);
        var party = await addPartyRes.Content.ReadFromJsonAsync<MatterPartyDto>();
        Assert.NotNull(party);
        Assert.Equal("OpposingParty", party.Role);

        var updatePartyRes = await client.PutAsJsonAsync(
            $"/api/matters/{matter.Id}/parties/{party.Id}",
            new UpsertMatterPartyRequest(null, "Vanguard Patents LLC", "OpposingCounsel", "Outside counsel"));
        Assert.Equal(HttpStatusCode.OK, updatePartyRes.StatusCode);
        var updatedParty = await updatePartyRes.Content.ReadFromJsonAsync<MatterPartyDto>();
        Assert.NotNull(updatedParty);
        Assert.Equal("OpposingCounsel", updatedParty.Role);

        var parties = await client.GetFromJsonAsync<List<MatterPartyDto>>($"/api/matters/{matter.Id}/parties");
        Assert.NotNull(parties);
        Assert.Single(parties);

        var deletePartyRes = await client.DeleteAsync($"/api/matters/{matter.Id}/parties/{party.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deletePartyRes.StatusCode);

        var remainingParties = await client.GetFromJsonAsync<List<MatterPartyDto>>($"/api/matters/{matter.Id}/parties");
        Assert.NotNull(remainingParties);
        Assert.Empty(remainingParties);
    }

    [Fact]
    public async Task Cross_tenant_matter_and_party_access_returns_not_found()
    {
        using var firmAClient = _factory.CreateBrowserClient();
        await RegisterFirmAsync(firmAClient, "Matters Isolation A LLP");

        var contactARes = await firmAClient.PostAsJsonAsync("/api/contacts", new UpsertContactRequest(
            "Person", "Noah", "Grant", null, "noah@grant.test", null, null, null));
        Assert.Equal(HttpStatusCode.Created, contactARes.StatusCode);
        var contactA = await contactARes.Content.ReadFromJsonAsync<ContactDto>();
        Assert.NotNull(contactA);

        var matterARes = await firmAClient.PostAsJsonAsync("/api/matters", new UpsertMatterRequest(
            Title: "Confidential Matter A",
            Description: null,
            ClientContactId: contactA.Id,
            ResponsibleAttorneyId: null,
            PracticeAreaId: null,
            Status: "Open",
            BillingArrangement: "Hourly",
            FlatFeeAmount: null,
            RetainerTarget: null,
            OpenedDate: null,
            ClosedDate: null));
        Assert.Equal(HttpStatusCode.Created, matterARes.StatusCode);
        var matterA = await matterARes.Content.ReadFromJsonAsync<MatterDetailDto>();
        Assert.NotNull(matterA);

        var partyARes = await firmAClient.PostAsJsonAsync(
            $"/api/matters/{matterA.Id}/parties",
            new UpsertMatterPartyRequest(null, "Secret Witness", "Witness", null));
        Assert.Equal(HttpStatusCode.Created, partyARes.StatusCode);
        var partyA = await partyARes.Content.ReadFromJsonAsync<MatterPartyDto>();
        Assert.NotNull(partyA);

        // Firm B attempts to access Firm A's matter, parties, and contact
        using var firmBClient = _factory.CreateBrowserClient();
        await RegisterFirmAsync(firmBClient, "Matters Isolation B LLP");

        Assert.Equal(HttpStatusCode.NotFound, (await firmBClient.GetAsync($"/api/matters/{matterA.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await firmBClient.DeleteAsync($"/api/matters/{matterA.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await firmBClient.GetAsync($"/api/matters/{matterA.Id}/parties")).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await firmBClient.PostAsJsonAsync(
                $"/api/matters/{matterA.Id}/parties",
                new UpsertMatterPartyRequest(null, "Intruder", "Other", null))).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await firmBClient.DeleteAsync($"/api/matters/{matterA.Id}/parties/{partyA.Id}")).StatusCode);

        // Firm B cannot create a matter referencing Firm A's contact
        var crossContactMatter = await firmBClient.PostAsJsonAsync("/api/matters", new UpsertMatterRequest(
            Title: "Cross-tenant attempt",
            Description: null,
            ClientContactId: contactA.Id,
            ResponsibleAttorneyId: null,
            PracticeAreaId: null,
            Status: "Open",
            BillingArrangement: "Hourly",
            FlatFeeAmount: null,
            RetainerTarget: null,
            OpenedDate: null,
            ClosedDate: null));
        Assert.Equal(HttpStatusCode.NotFound, crossContactMatter.StatusCode);

        // Firm B's list does not include Firm A's matter
        var firmBList = await firmBClient.GetFromJsonAsync<PagedMattersResponse>("/api/matters");
        Assert.NotNull(firmBList);
        Assert.Empty(firmBList.Items);
    }

    private static async Task<AuthUserResponse> RegisterFirmAsync(HttpClient client, string firmName)
    {
        var email = $"admin-{Guid.NewGuid():N}@lexbill.test";
        var res = await client.PostAsJsonAsync("/api/auth/register-firm", new RegisterFirmRequest(
            FirmName: firmName,
            FullName: "Firm Admin",
            Email: email,
            Password: "Password123"));
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);

        var payload = await res.Content.ReadFromJsonAsync<AuthUserResponse>();
        Assert.NotNull(payload);
        return payload;
    }
}
