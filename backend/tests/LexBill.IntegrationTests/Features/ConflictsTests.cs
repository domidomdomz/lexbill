using System.Net;
using System.Net.Http.Json;
using LexBill.Api.Common.Audit;
using LexBill.Api.Features.Auth;
using LexBill.Api.Features.Conflicts;
using LexBill.Api.Features.Contacts;
using LexBill.Api.Persistence;
using LexBill.Api.Persistence.Entities;
using LexBill.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LexBill.IntegrationTests.Features;

[Collection(PostgresCollection.Name)]
public sealed class ConflictsTests(PostgresFixture postgres) : IAsyncLifetime
{
    private LexBillWebAppFactory _factory = null!;

    public async Task InitializeAsync()
    {
        _factory = new LexBillWebAppFactory(postgres.ConnectionString);
        await _factory.EnsureMigratedAsync();
    }

    public Task DisposeAsync() => _factory.DisposeAsync().AsTask();

    [Fact]
    public async Task Search_finds_fuzzy_and_ilike_matches_across_contacts_and_matter_parties_and_flags_opposing_party()
    {
        using var client = _factory.CreateBrowserClient();
        var admin = await RegisterFirmAsync(client, "Conflicts Test LLP");

        // Create a client contact and an opposing-party contact
        var clientContact = await CreateContactAsync(client, "Person", "Avery", "Sterling", null, "avery@sterling.test");
        var opposingContact = await CreateContactAsync(client, "Organization", null, null, "Meridian Holdings Corp", "legal@meridian.test");

        // Seed a Matter with an OpposingParty and a Witness in the current firm
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var firmId = await db.Users.IgnoreQueryFilters()
                .Where(u => u.Id == admin.Id)
                .Select(u => u.FirmId)
                .SingleAsync();

            var now = DateTimeOffset.UtcNow;
            var matter = new Matter
            {
                Id = Guid.NewGuid(),
                FirmId = firmId,
                Code = "MAT-0001",
                Title = "Sterling v. Meridian Holdings",
                ClientContactId = clientContact.Id,
                ResponsibleAttorneyId = admin.Id,
                Status = MatterStatus.Open,
                BillingArrangement = BillingArrangement.Hourly,
                OpenedDate = DateOnly.FromDateTime(DateTime.UtcNow),
                CreatedAt = now,
                UpdatedAt = now,
            };

            db.Matters.Add(matter);
            db.MatterParties.AddRange(
                new MatterParty
                {
                    Id = Guid.NewGuid(),
                    FirmId = firmId,
                    MatterId = matter.Id,
                    ContactId = opposingContact.Id,
                    Name = "Meridian Holdings Corp",
                    Role = MatterPartyRole.OpposingParty,
                    CreatedAt = now,
                },
                new MatterParty
                {
                    Id = Guid.NewGuid(),
                    FirmId = firmId,
                    MatterId = matter.Id,
                    ContactId = null,
                    Name = "Jonathon Vance",
                    Role = MatterPartyRole.Witness,
                    CreatedAt = now,
                });

            await db.SaveChangesAsync();
        }

        // 1. ILike + OpposingParty flagging ("meridian" substring)
        var res = await client.GetAsync("/api/conflicts/search?q=meridian");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        var body = await res.Content.ReadFromJsonAsync<ConflictSearchResponse>();
        Assert.NotNull(body);
        Assert.True(body.HasPotentialConflict);
        Assert.Equal(1, body.OpposingPartyMatchCount);
        Assert.True(body.TotalMatches >= 2); // Contact + MatterParty

        // OpposingParty match must be sorted first
        var first = body.Matches[0];
        Assert.Equal("MatterParty", first.Source);
        Assert.Equal("OpposingParty", first.PartyRole);
        Assert.True(first.IsOpposingParty);
        Assert.Equal("MAT-0001", first.MatterCode);
        Assert.Equal("Sterling v. Meridian Holdings", first.MatterTitle);

        Assert.Contains(body.Matches, m => m.Source == "Contact" && m.DisplayName == "Meridian Holdings Corp");

        // 2. Fuzzy pg_trgm match (spelling variation "Jonathan Vance" -> "Jonathon Vance")
        var fuzzyRes = await client.GetAsync("/api/conflicts/search?q=Jonathan%20Vance");
        Assert.Equal(HttpStatusCode.OK, fuzzyRes.StatusCode);

        var fuzzyBody = await fuzzyRes.Content.ReadFromJsonAsync<ConflictSearchResponse>();
        Assert.NotNull(fuzzyBody);
        Assert.True(fuzzyBody.HasPotentialConflict);
        Assert.Equal(0, fuzzyBody.OpposingPartyMatchCount);
        Assert.Contains(fuzzyBody.Matches, m =>
            m.Source == "MatterParty" &&
            m.DisplayName == "Jonathon Vance" &&
            m.PartyRole == "Witness" &&
            !m.IsOpposingParty &&
            m.SimilarityScore >= ConflictEndpoints.SimilarityThreshold);
    }

    [Fact]
    public async Task Search_is_strictly_isolated_to_current_firm()
    {
        using var firmAClient = _factory.CreateBrowserClient();
        var adminA = await RegisterFirmAsync(firmAClient, "Firm Alpha Conflicts");

        var contactA = await CreateContactAsync(firmAClient, "Organization", null, null, "Zeta Quantum Systems", "zeta@alpha.test");

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var firmAId = await db.Users.IgnoreQueryFilters()
                .Where(u => u.Id == adminA.Id)
                .Select(u => u.FirmId)
                .SingleAsync();

            var now = DateTimeOffset.UtcNow;
            var matter = new Matter
            {
                Id = Guid.NewGuid(),
                FirmId = firmAId,
                Code = "MAT-0001",
                Title = "Alpha v. Zeta",
                ClientContactId = contactA.Id,
                Status = MatterStatus.Open,
                BillingArrangement = BillingArrangement.Hourly,
                OpenedDate = DateOnly.FromDateTime(DateTime.UtcNow),
                CreatedAt = now,
                UpdatedAt = now,
            };

            db.Matters.Add(matter);
            db.MatterParties.Add(new MatterParty
            {
                Id = Guid.NewGuid(),
                FirmId = firmAId,
                MatterId = matter.Id,
                Name = "Zeta Quantum Systems",
                Role = MatterPartyRole.OpposingParty,
                CreatedAt = now,
            });
            await db.SaveChangesAsync();
        }

        // Firm B searches the exact same name -> 0 matches
        using var firmBClient = _factory.CreateBrowserClient();
        await RegisterFirmAsync(firmBClient, "Firm Beta Conflicts");

        var res = await firmBClient.GetAsync("/api/conflicts/search?q=Zeta%20Quantum");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        var body = await res.Content.ReadFromJsonAsync<ConflictSearchResponse>();
        Assert.NotNull(body);
        Assert.False(body.HasPotentialConflict);
        Assert.Equal(0, body.TotalMatches);
        Assert.Equal(0, body.OpposingPartyMatchCount);
        Assert.Empty(body.Matches);
    }

    [Fact]
    public async Task Search_rejects_short_or_empty_query_with_400()
    {
        using var client = _factory.CreateBrowserClient();
        await RegisterFirmAsync(client, "Validation Conflicts LLP");

        var emptyRes = await client.GetAsync("/api/conflicts/search?q=");
        Assert.Equal(HttpStatusCode.BadRequest, emptyRes.StatusCode);

        var oneCharRes = await client.GetAsync("/api/conflicts/search?q=a");
        Assert.Equal(HttpStatusCode.BadRequest, oneCharRes.StatusCode);
    }

    [Fact]
    public async Task Search_invokes_audit_writer_hook()
    {
        var spy = new SpyAuditWriter();
        using var customFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IAuditWriter>();
                services.AddSingleton<IAuditWriter>(spy);
            });
        });

        using var client = customFactory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true,
            BaseAddress = new Uri("https://localhost"),
        });
        client.DefaultRequestHeaders.Add("Origin", "https://localhost");

        await RegisterFirmAsync(client, "Audit Hook Conflicts LLP");
        await CreateContactAsync(client, "Person", "Clara", "Oswald", null, "clara@oswald.test");

        var res = await client.GetAsync("/api/conflicts/search?q=Clara");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        Assert.Single(spy.Events);
        Assert.Equal("ConflictCheck.Searched", spy.Events[0].Action);
        Assert.Equal("ConflictCheck", spy.Events[0].EntityType);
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

    private static async Task<ContactDto> CreateContactAsync(
        HttpClient client,
        string type,
        string? firstName,
        string? lastName,
        string? orgName,
        string? email)
    {
        var res = await client.PostAsJsonAsync("/api/contacts", new UpsertContactRequest(
            type, firstName, lastName, orgName, email, null, null, null));
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var contact = await res.Content.ReadFromJsonAsync<ContactDto>();
        Assert.NotNull(contact);
        return contact;
    }

    private sealed class SpyAuditWriter : IAuditWriter
    {
        public List<AuditEvent> Events { get; } = [];

        public Task WriteAsync(AuditEvent auditEvent, CancellationToken ct = default)
        {
            Events.Add(auditEvent);
            return Task.CompletedTask;
        }
    }
}
