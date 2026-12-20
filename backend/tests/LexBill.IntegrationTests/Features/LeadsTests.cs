using System.Net;
using System.Net.Http.Json;
using LexBill.Api.Features.Auth;
using LexBill.Api.Features.Contacts;
using LexBill.Api.Features.FirmSettings;
using LexBill.Api.Features.Leads;
using LexBill.IntegrationTests.Infrastructure;

namespace LexBill.IntegrationTests.Features;

[Collection(PostgresCollection.Name)]
public sealed class LeadsTests(PostgresFixture postgres) : IAsyncLifetime
{
    private LexBillWebAppFactory _factory = null!;

    public async Task InitializeAsync()
    {
        _factory = new LexBillWebAppFactory(postgres.ConnectionString);
        await _factory.EnsureMigratedAsync();
    }

    public Task DisposeAsync() => _factory.DisposeAsync().AsTask();

    [Fact]
    public async Task Can_create_update_move_stage_log_notes_and_delete_lead()
    {
        using var client = _factory.CreateBrowserClient();
        var admin = await RegisterFirmAsync(client, "Leads CRUD LLP");

        var stages = await client.GetFromJsonAsync<List<LeadStageDto>>("/api/firm/lead-stages");
        Assert.NotNull(stages);
        Assert.True(stages.Count >= 2);
        var firstStage = stages[0];
        var secondStage = stages[1];

        var contactRes = await client.PostAsJsonAsync("/api/contacts", new UpsertContactRequest(
            "Person", "Elena", "Reyes", null, "elena@reyes.test", null, null, null));
        Assert.Equal(HttpStatusCode.Created, contactRes.StatusCode);
        var contact = await contactRes.Content.ReadFromJsonAsync<ContactDto>();
        Assert.NotNull(contact);

        // Create lead
        var createRes = await client.PostAsJsonAsync("/api/leads", new UpsertLeadRequest(
            Title: "Series A Corporate Counsel",
            LeadStageId: firstStage.Id,
            ContactId: contact.Id,
            AssignedAttorneyId: admin.Id,
            EstimatedValue: 25000m,
            Source: "Referral",
            Description: "Referred by venture partner."));
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);

        var created = await createRes.Content.ReadFromJsonAsync<LeadDetailDto>();
        Assert.NotNull(created);
        Assert.Equal("Series A Corporate Counsel", created.Title);
        Assert.Equal(firstStage.Id, created.LeadStageId);
        Assert.Equal(firstStage.Name, created.LeadStageName);
        Assert.Equal(contact.Id, created.ContactId);
        Assert.Equal("Elena Reyes", created.ContactName);
        Assert.Equal(admin.Id, created.AssignedAttorneyId);
        Assert.Equal(25000m, created.EstimatedValue);
        Assert.Empty(created.Notes);

        // Update lead
        var updateRes = await client.PutAsJsonAsync($"/api/leads/{created.Id}", new UpsertLeadRequest(
            Title: "Series A Corporate Counsel (Expanded)",
            LeadStageId: firstStage.Id,
            ContactId: contact.Id,
            AssignedAttorneyId: admin.Id,
            EstimatedValue: 35000m,
            Source: "Partner Referral",
            Description: "Added IP diligence scope."));
        Assert.Equal(HttpStatusCode.OK, updateRes.StatusCode);

        var updated = await updateRes.Content.ReadFromJsonAsync<LeadDetailDto>();
        Assert.NotNull(updated);
        Assert.Equal("Series A Corporate Counsel (Expanded)", updated.Title);
        Assert.Equal(35000m, updated.EstimatedValue);

        // Move stage across firm LeadStages
        var moveRes = await client.PatchAsJsonAsync(
            $"/api/leads/{created.Id}/stage",
            new MoveLeadStageRequest(secondStage.Id));
        Assert.Equal(HttpStatusCode.OK, moveRes.StatusCode);

        var moved = await moveRes.Content.ReadFromJsonAsync<LeadDetailDto>();
        Assert.NotNull(moved);
        Assert.Equal(secondStage.Id, moved.LeadStageId);
        Assert.Equal(secondStage.Name, moved.LeadStageName);

        // Log timestamped activity notes
        var note1Res = await client.PostAsJsonAsync(
            $"/api/leads/{created.Id}/notes",
            new CreateActivityNoteRequest("Initial discovery call completed."));
        Assert.Equal(HttpStatusCode.Created, note1Res.StatusCode);
        var note1 = await note1Res.Content.ReadFromJsonAsync<ActivityNoteDto>();
        Assert.NotNull(note1);
        Assert.Equal(admin.Id, note1.AuthorUserId);
        Assert.Equal("Initial discovery call completed.", note1.Body);
        Assert.NotEqual(default, note1.CreatedAt);

        var note2Res = await client.PostAsJsonAsync(
            $"/api/leads/{created.Id}/notes",
            new CreateActivityNoteRequest("Sent engagement letter draft."));
        Assert.Equal(HttpStatusCode.Created, note2Res.StatusCode);
        var note2 = await note2Res.Content.ReadFromJsonAsync<ActivityNoteDto>();
        Assert.NotNull(note2);

        // List notes
        var notes = await client.GetFromJsonAsync<List<ActivityNoteDto>>($"/api/leads/{created.Id}/notes");
        Assert.NotNull(notes);
        Assert.Equal(2, notes.Count);

        // Detail includes notes
        var detail = await client.GetFromJsonAsync<LeadDetailDto>($"/api/leads/{created.Id}");
        Assert.NotNull(detail);
        Assert.Equal(2, detail.Notes.Count);

        // Delete one note
        var deleteNoteRes = await client.DeleteAsync($"/api/leads/{created.Id}/notes/{note1.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteNoteRes.StatusCode);

        var notesAfterDelete = await client.GetFromJsonAsync<List<ActivityNoteDto>>($"/api/leads/{created.Id}/notes");
        Assert.NotNull(notesAfterDelete);
        Assert.Single(notesAfterDelete);
        Assert.Equal(note2.Id, notesAfterDelete[0].Id);

        // Delete lead
        var deleteLeadRes = await client.DeleteAsync($"/api/leads/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteLeadRes.StatusCode);

        var getDeletedRes = await client.GetAsync($"/api/leads/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, getDeletedRes.StatusCode);
    }

    [Fact]
    public async Task List_supports_search_stage_filter_and_pagination()
    {
        using var client = _factory.CreateBrowserClient();
        await RegisterFirmAsync(client, "Leads Filter LLP");

        var stages = await client.GetFromJsonAsync<List<LeadStageDto>>("/api/firm/lead-stages");
        Assert.NotNull(stages);
        var stage1 = stages[0];
        var stage2 = stages[1];

        var r1 = await client.PostAsJsonAsync("/api/leads", new UpsertLeadRequest(
            "Patent Filing Alpha", stage1.Id, null, null, 10000m, "Website", null));
        Assert.Equal(HttpStatusCode.Created, r1.StatusCode);

        var r2 = await client.PostAsJsonAsync("/api/leads", new UpsertLeadRequest(
            "Patent Litigation Beta", stage2.Id, null, null, 50000m, "Referral", null));
        Assert.Equal(HttpStatusCode.Created, r2.StatusCode);

        var r3 = await client.PostAsJsonAsync("/api/leads", new UpsertLeadRequest(
            "Employment Contract Review", stage1.Id, null, null, 5000m, "Website", null));
        Assert.Equal(HttpStatusCode.Created, r3.StatusCode);

        // Filter by stage
        var stage1Leads = await client.GetFromJsonAsync<PagedLeadsResponse>($"/api/leads?stageId={stage1.Id}");
        Assert.NotNull(stage1Leads);
        Assert.Equal(2, stage1Leads.TotalCount);
        Assert.All(stage1Leads.Items, l => Assert.Equal(stage1.Id, l.LeadStageId));

        // Search by query (ILike)
        var patentLeads = await client.GetFromJsonAsync<PagedLeadsResponse>("/api/leads?q=patent");
        Assert.NotNull(patentLeads);
        Assert.Equal(2, patentLeads.TotalCount);

        // Pagination
        var page1 = await client.GetFromJsonAsync<PagedLeadsResponse>("/api/leads?page=1&pageSize=2");
        Assert.NotNull(page1);
        Assert.Equal(3, page1.TotalCount);
        Assert.Equal(2, page1.TotalPages);
        Assert.Equal(2, page1.Items.Count);
    }

    [Fact]
    public async Task Billing_and_Staff_can_view_leads_but_receive_403_on_mutations()
    {
        using var adminClient = _factory.CreateBrowserClient();
        await RegisterFirmAsync(adminClient, "Leads RBAC LLP");

        var stages = await adminClient.GetFromJsonAsync<List<LeadStageDto>>("/api/firm/lead-stages");
        Assert.NotNull(stages);
        var stage1 = stages[0];
        var stage2 = stages[1];

        var leadRes = await adminClient.PostAsJsonAsync("/api/leads", new UpsertLeadRequest(
            "M&A Advisory", stage1.Id, null, null, 75000m, "Referral", null));
        Assert.Equal(HttpStatusCode.Created, leadRes.StatusCode);
        var lead = await leadRes.Content.ReadFromJsonAsync<LeadDetailDto>();
        Assert.NotNull(lead);

        var staffEmail = $"staff-{Guid.NewGuid():N}@lexbill.test";
        var createUserRes = await adminClient.PostAsJsonAsync("/api/firm/users", new CreateFirmUserRequest(
            FullName: "Intake Staff",
            Email: staffEmail,
            Password: "Password123",
            Role: "Staff"));
        Assert.Equal(HttpStatusCode.Created, createUserRes.StatusCode);

        using var staffClient = _factory.CreateBrowserClient();
        var loginRes = await staffClient.PostAsJsonAsync("/api/auth/login", new LoginRequest(staffEmail, "Password123"));
        Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);

        // Staff can view leads and notes
        Assert.Equal(HttpStatusCode.OK, (await staffClient.GetAsync("/api/leads")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await staffClient.GetAsync($"/api/leads/{lead.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await staffClient.GetAsync($"/api/leads/{lead.Id}/notes")).StatusCode);

        // Staff gets 403 on mutations
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await staffClient.PostAsJsonAsync("/api/leads", new UpsertLeadRequest("Blocked", stage1.Id, null, null, null, null, null))).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await staffClient.PatchAsJsonAsync($"/api/leads/{lead.Id}/stage", new MoveLeadStageRequest(stage2.Id))).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await staffClient.PostAsJsonAsync($"/api/leads/{lead.Id}/notes", new CreateActivityNoteRequest("Blocked note"))).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await staffClient.DeleteAsync($"/api/leads/{lead.Id}")).StatusCode);
    }

    [Fact]
    public async Task FirmB_cannot_view_update_move_note_or_delete_FirmA_lead_or_use_FirmA_stage_returns_404()
    {
        using var firmAClient = _factory.CreateBrowserClient();
        await RegisterFirmAsync(firmAClient, "Leads Tenant A LLP");

        var firmAStages = await firmAClient.GetFromJsonAsync<List<LeadStageDto>>("/api/firm/lead-stages");
        Assert.NotNull(firmAStages);
        var firmAStage = firmAStages[0];

        var createLeadRes = await firmAClient.PostAsJsonAsync("/api/leads", new UpsertLeadRequest(
            "Confidential Deal", firmAStage.Id, null, null, 100000m, "Direct", null));
        Assert.Equal(HttpStatusCode.Created, createLeadRes.StatusCode);
        var firmALead = await createLeadRes.Content.ReadFromJsonAsync<LeadDetailDto>();
        Assert.NotNull(firmALead);

        var noteRes = await firmAClient.PostAsJsonAsync(
            $"/api/leads/{firmALead.Id}/notes",
            new CreateActivityNoteRequest("Private Firm A note"));
        Assert.Equal(HttpStatusCode.Created, noteRes.StatusCode);
        var firmANote = await noteRes.Content.ReadFromJsonAsync<ActivityNoteDto>();
        Assert.NotNull(firmANote);

        using var firmBClient = _factory.CreateBrowserClient();
        await RegisterFirmAsync(firmBClient, "Leads Tenant B LLP");

        var firmBStages = await firmBClient.GetFromJsonAsync<List<LeadStageDto>>("/api/firm/lead-stages");
        Assert.NotNull(firmBStages);
        var firmBStage = firmBStages[0];

        // List is isolated
        var firmBList = await firmBClient.GetFromJsonAsync<PagedLeadsResponse>("/api/leads");
        Assert.NotNull(firmBList);
        Assert.Empty(firmBList.Items);

        // Direct GET/PUT/PATCH/DELETE/Notes on Firm A's lead return 404
        Assert.Equal(HttpStatusCode.NotFound, (await firmBClient.GetAsync($"/api/leads/{firmALead.Id}")).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await firmBClient.PutAsJsonAsync($"/api/leads/{firmALead.Id}", new UpsertLeadRequest("Hijack", firmBStage.Id, null, null, null, null, null))).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await firmBClient.PatchAsJsonAsync($"/api/leads/{firmALead.Id}/stage", new MoveLeadStageRequest(firmBStage.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await firmBClient.DeleteAsync($"/api/leads/{firmALead.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await firmBClient.GetAsync($"/api/leads/{firmALead.Id}/notes")).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await firmBClient.PostAsJsonAsync($"/api/leads/{firmALead.Id}/notes", new CreateActivityNoteRequest("Injected"))).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await firmBClient.DeleteAsync($"/api/leads/{firmALead.Id}/notes/{firmANote.Id}")).StatusCode);

        // Firm B cannot create a lead referencing Firm A's stage
        var crossStageRes = await firmBClient.PostAsJsonAsync("/api/leads", new UpsertLeadRequest(
            "Cross-Tenant Stage Lead", firmAStage.Id, null, null, null, null, null));
        Assert.Equal(HttpStatusCode.NotFound, crossStageRes.StatusCode);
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
