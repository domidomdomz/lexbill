using System.Net;
using System.Net.Http.Json;
using LexBill.Api.Features.Auth;
using LexBill.Api.Features.Contacts;
using LexBill.Api.Features.FirmSettings;
using LexBill.IntegrationTests.Infrastructure;

namespace LexBill.IntegrationTests.Features;

[Collection(PostgresCollection.Name)]
public sealed class ContactsTests(PostgresFixture postgres) : IAsyncLifetime
{
    private LexBillWebAppFactory _factory = null!;

    public async Task InitializeAsync()
    {
        _factory = new LexBillWebAppFactory(postgres.ConnectionString);
        await _factory.EnsureMigratedAsync();
    }

    public Task DisposeAsync() => _factory.DisposeAsync().AsTask();

    [Fact]
    public async Task Can_create_read_update_and_delete_person_and_organization_contacts()
    {
        using var client = _factory.CreateBrowserClient();
        await RegisterFirmAsync(client, "Contacts CRUD LLP");

        // Create Person contact
        var createPersonRes = await client.PostAsJsonAsync("/api/contacts", new UpsertContactRequest(
            Type: "Person",
            FirstName: "Maria",
            LastName: "Santos",
            OrganizationName: "Santos Holdings",
            Email: "maria@santos.test",
            Phone: "+1-555-0101",
            Address: "100 Main St",
            Notes: "VIP client"));
        Assert.Equal(HttpStatusCode.Created, createPersonRes.StatusCode);

        var person = await createPersonRes.Content.ReadFromJsonAsync<ContactDto>();
        Assert.NotNull(person);
        Assert.Equal("Person", person.Type);
        Assert.Equal("Maria Santos", person.DisplayName);
        Assert.Equal("Maria", person.FirstName);
        Assert.Equal("Santos", person.LastName);
        Assert.Equal("Santos Holdings", person.OrganizationName);
        Assert.Equal("maria@santos.test", person.Email);

        // Create Organization contact
        var createOrgRes = await client.PostAsJsonAsync("/api/contacts", new UpsertContactRequest(
            Type: "Organization",
            FirstName: null,
            LastName: null,
            OrganizationName: "Apex Logistics Corp",
            Email: "legal@apex.test",
            Phone: "+1-555-0202",
            Address: "200 Harbor Blvd",
            Notes: null));
        Assert.Equal(HttpStatusCode.Created, createOrgRes.StatusCode);

        var org = await createOrgRes.Content.ReadFromJsonAsync<ContactDto>();
        Assert.NotNull(org);
        Assert.Equal("Organization", org.Type);
        Assert.Equal("Apex Logistics Corp", org.DisplayName);

        // Get by Id
        var getRes = await client.GetAsync($"/api/contacts/{person.Id}");
        Assert.Equal(HttpStatusCode.OK, getRes.StatusCode);
        var fetched = await getRes.Content.ReadFromJsonAsync<ContactDto>();
        Assert.NotNull(fetched);
        Assert.Equal("Maria Santos", fetched.DisplayName);

        // Update Person contact
        var updateRes = await client.PutAsJsonAsync($"/api/contacts/{person.Id}", new UpsertContactRequest(
            Type: "Person",
            FirstName: "Maria",
            LastName: "Santos-Reyes",
            OrganizationName: "Santos Holdings",
            Email: "maria.reyes@santos.test",
            Phone: "+1-555-0199",
            Address: "101 Main St",
            Notes: "Updated note"));
        Assert.Equal(HttpStatusCode.OK, updateRes.StatusCode);
        var updated = await updateRes.Content.ReadFromJsonAsync<ContactDto>();
        Assert.NotNull(updated);
        Assert.Equal("Maria Santos-Reyes", updated.DisplayName);
        Assert.Equal("maria.reyes@santos.test", updated.Email);

        // Delete Organization contact
        var deleteRes = await client.DeleteAsync($"/api/contacts/{org.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteRes.StatusCode);

        var getDeletedRes = await client.GetAsync($"/api/contacts/{org.Id}");
        Assert.Equal(HttpStatusCode.NotFound, getDeletedRes.StatusCode);
    }

    [Fact]
    public async Task ILike_search_filters_by_name_email_phone_and_supports_type_and_pagination()
    {
        using var client = _factory.CreateBrowserClient();
        await RegisterFirmAsync(client, "Contacts Search LLP");

        var contacts = new[]
        {
            new UpsertContactRequest("Person", "Alice", "Zephyr", null, "alice.z@example.test", "555-1111", null, null),
            new UpsertContactRequest("Person", "Bob", "Vanguard", null, "bob@vanguard.test", "555-2222", null, null),
            new UpsertContactRequest("Organization", null, null, "Vanguard Ventures LLC", "info@vv.test", "555-3333", null, null),
            new UpsertContactRequest("Person", "Charlie", "Adams", null, "charlie@example.test", "555-4444", null, null),
        };

        foreach (var c in contacts)
        {
            var res = await client.PostAsJsonAsync("/api/contacts", c);
            Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        }

        // Case-insensitive ILike search on name/org
        var searchRes = await client.GetFromJsonAsync<PagedContactsResponse>("/api/contacts?q=vanguard");
        Assert.NotNull(searchRes);
        Assert.Equal(2, searchRes.TotalCount);
        Assert.All(searchRes.Items, i => Assert.Contains("Vanguard", i.DisplayName, StringComparison.OrdinalIgnoreCase));

        // Search by email
        var emailSearch = await client.GetFromJsonAsync<PagedContactsResponse>("/api/contacts?q=ALICE.Z@");
        Assert.NotNull(emailSearch);
        Assert.Single(emailSearch.Items);
        Assert.Equal("Alice Zephyr", emailSearch.Items[0].DisplayName);

        // Search by phone
        var phoneSearch = await client.GetFromJsonAsync<PagedContactsResponse>("/api/contacts?q=555-4444");
        Assert.NotNull(phoneSearch);
        Assert.Single(phoneSearch.Items);
        Assert.Equal("Charlie Adams", phoneSearch.Items[0].DisplayName);

        // Filter by type
        var orgOnly = await client.GetFromJsonAsync<PagedContactsResponse>("/api/contacts?type=Organization");
        Assert.NotNull(orgOnly);
        Assert.Equal(1, orgOnly.TotalCount);
        Assert.Equal("Vanguard Ventures LLC", orgOnly.Items[0].DisplayName);

        // Pagination (4 total, pageSize=2 -> 2 pages)
        var page1 = await client.GetFromJsonAsync<PagedContactsResponse>("/api/contacts?page=1&pageSize=2");
        Assert.NotNull(page1);
        Assert.Equal(4, page1.TotalCount);
        Assert.Equal(2, page1.TotalPages);
        Assert.Equal(2, page1.Items.Count);
        Assert.Equal("Alice Zephyr", page1.Items[0].DisplayName);
        Assert.Equal("Bob Vanguard", page1.Items[1].DisplayName);

        var page2 = await client.GetFromJsonAsync<PagedContactsResponse>("/api/contacts?page=2&pageSize=2");
        Assert.NotNull(page2);
        Assert.Equal(2, page2.Items.Count);
        Assert.Equal("Charlie Adams", page2.Items[0].DisplayName);
        Assert.Equal("Vanguard Ventures LLC", page2.Items[1].DisplayName);
    }

    [Fact]
    public async Task Validation_rejects_invalid_person_or_organization_payloads()
    {
        using var client = _factory.CreateBrowserClient();
        await RegisterFirmAsync(client, "Contacts Validation LLP");

        // Person without LastName
        var badPerson = await client.PostAsJsonAsync("/api/contacts", new UpsertContactRequest(
            "Person", "OnlyFirst", "", null, null, null, null, null));
        Assert.Equal(HttpStatusCode.BadRequest, badPerson.StatusCode);

        // Organization without OrganizationName
        var badOrg = await client.PostAsJsonAsync("/api/contacts", new UpsertContactRequest(
            "Organization", null, null, "   ", null, null, null, null));
        Assert.Equal(HttpStatusCode.BadRequest, badOrg.StatusCode);

        // Invalid email
        var badEmail = await client.PostAsJsonAsync("/api/contacts", new UpsertContactRequest(
            "Person", "Jane", "Doe", null, "not-an-email", null, null, null));
        Assert.Equal(HttpStatusCode.BadRequest, badEmail.StatusCode);
    }

    [Fact]
    public async Task Billing_role_can_view_contacts_but_receives_403_on_mutations()
    {
        using var adminClient = _factory.CreateBrowserClient();
        await RegisterFirmAsync(adminClient, "Contacts RBAC LLP");

        var createRes = await adminClient.PostAsJsonAsync("/api/contacts", new UpsertContactRequest(
            "Person", "Elena", "Reyes", null, "elena@reyes.test", null, null, null));
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var contact = await createRes.Content.ReadFromJsonAsync<ContactDto>();
        Assert.NotNull(contact);

        var billingEmail = $"billing-{Guid.NewGuid():N}@lexbill.test";
        var createUserRes = await adminClient.PostAsJsonAsync("/api/firm/users", new CreateFirmUserRequest(
            FullName: "Billing Clerk",
            Email: billingEmail,
            Password: "Password123",
            Role: "Billing"));
        Assert.Equal(HttpStatusCode.Created, createUserRes.StatusCode);

        using var billingClient = _factory.CreateBrowserClient();
        var loginRes = await billingClient.PostAsJsonAsync("/api/auth/login", new LoginRequest(billingEmail, "Password123"));
        Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);

        // Billing can view list and detail
        var listRes = await billingClient.GetAsync("/api/contacts");
        Assert.Equal(HttpStatusCode.OK, listRes.StatusCode);

        var getRes = await billingClient.GetAsync($"/api/contacts/{contact.Id}");
        Assert.Equal(HttpStatusCode.OK, getRes.StatusCode);

        // Billing gets 403 on create, update, delete
        var postRes = await billingClient.PostAsJsonAsync("/api/contacts", new UpsertContactRequest(
            "Person", "Blocked", "User", null, null, null, null, null));
        Assert.Equal(HttpStatusCode.Forbidden, postRes.StatusCode);

        var putRes = await billingClient.PutAsJsonAsync($"/api/contacts/{contact.Id}", new UpsertContactRequest(
            "Person", "Elena", "Modified", null, null, null, null, null));
        Assert.Equal(HttpStatusCode.Forbidden, putRes.StatusCode);

        var delRes = await billingClient.DeleteAsync($"/api/contacts/{contact.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, delRes.StatusCode);
    }

    [Fact]
    public async Task FirmB_cannot_view_update_or_delete_FirmA_contact_returns_404_and_list_is_isolated()
    {
        using var firmAClient = _factory.CreateBrowserClient();
        await RegisterFirmAsync(firmAClient, "Contacts Tenant A LLP");

        var createRes = await firmAClient.PostAsJsonAsync("/api/contacts", new UpsertContactRequest(
            "Organization", null, null, "Secret Client Corp", "secret@client.test", null, null, null));
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var firmAContact = await createRes.Content.ReadFromJsonAsync<ContactDto>();
        Assert.NotNull(firmAContact);

        using var firmBClient = _factory.CreateBrowserClient();
        await RegisterFirmAsync(firmBClient, "Contacts Tenant B LLP");

        // List is isolated
        var firmBList = await firmBClient.GetFromJsonAsync<PagedContactsResponse>("/api/contacts");
        Assert.NotNull(firmBList);
        Assert.Empty(firmBList.Items);

        // Direct GET/PUT/DELETE return 404
        var getRes = await firmBClient.GetAsync($"/api/contacts/{firmAContact.Id}");
        Assert.Equal(HttpStatusCode.NotFound, getRes.StatusCode);

        var putRes = await firmBClient.PutAsJsonAsync($"/api/contacts/{firmAContact.Id}", new UpsertContactRequest(
            "Organization", null, null, "Hijacked Corp", null, null, null, null));
        Assert.Equal(HttpStatusCode.NotFound, putRes.StatusCode);

        var delRes = await firmBClient.DeleteAsync($"/api/contacts/{firmAContact.Id}");
        Assert.Equal(HttpStatusCode.NotFound, delRes.StatusCode);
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
