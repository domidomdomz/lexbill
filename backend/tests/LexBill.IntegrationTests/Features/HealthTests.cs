using System.Net;
using System.Net.Http.Json;
using LexBill.Api.Common.Tenancy;
using LexBill.Api.Persistence;
using LexBill.Api.Persistence.Entities;
using LexBill.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace LexBill.IntegrationTests.Features;

[Collection(PostgresCollection.Name)]
public sealed class HealthTests(PostgresFixture postgres) : IAsyncLifetime
{
    private LexBillWebAppFactory _factory = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _factory = new LexBillWebAppFactory(postgres.ConnectionString);
        await _factory.EnsureMigratedAsync();
        _client = _factory.CreateBrowserClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task Health_endpoint_returns_200_ok()
    {
        var response = await _client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.Contains("RateLimit-Limit"));
        Assert.True(response.Headers.Contains("RateLimit-Remaining"));
        Assert.True(response.Headers.Contains("RateLimit-Reset"));
        Assert.True(response.Headers.Contains("X-API-Version"));
        var payload = await response.Content.ReadFromJsonAsync<HealthPayload>();
        Assert.Equal("ok", payload?.Status);
    }

    [Fact]
    public async Task Health_ready_endpoint_returns_200_when_database_is_reachable()
    {
        var response = await _client.GetAsync("/api/health/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<HealthPayload>();
        Assert.Equal("ready", payload?.Status);
    }

    [Fact]
    public async Task Unknown_api_route_returns_404_problem_details_json()
    {
        var response = await _client.GetAsync("/api/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"status\":404", body);
        Assert.Contains("\"title\":", body);
    }

    [Fact]
    public async Task Tenant_query_filter_isolates_practice_areas_between_firms()
    {
        var firmA = new Firm { Id = Guid.NewGuid(), Name = "Firm A LLP", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow };
        var firmB = new Firm { Id = Guid.NewGuid(), Name = "Firm B LLP", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow };

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(postgres.ConnectionString)
            .Options;

        await using (var seedDb = new AppDbContext(options, new StaticTenantContext(null)))
        {
            seedDb.Firms.AddRange(firmA, firmB);
            seedDb.PracticeAreas.Add(new PracticeArea
            {
                Id = Guid.NewGuid(),
                FirmId = firmA.Id,
                Name = "Corporate Law",
                IsActive = true,
                SortOrder = 1,
                CreatedAt = DateTimeOffset.UtcNow,
            });
            seedDb.PracticeAreas.Add(new PracticeArea
            {
                Id = Guid.NewGuid(),
                FirmId = firmB.Id,
                Name = "Family Law",
                IsActive = true,
                SortOrder = 1,
                CreatedAt = DateTimeOffset.UtcNow,
            });
            await seedDb.SaveChangesAsync();
        }

        await using var firmBDb = new AppDbContext(options, new StaticTenantContext(firmB.Id));
        var areas = await firmBDb.PracticeAreas.ToListAsync();

        var onlyArea = Assert.Single(areas);
        Assert.Equal(firmB.Id, onlyArea.FirmId);
        Assert.Equal("Family Law", onlyArea.Name);
    }

    [Fact]
    public async Task SaveChanges_blocks_cross_tenant_modification()
    {
        var firmA = new Firm { Id = Guid.NewGuid(), Name = "Guard Firm A", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow };
        var firmB = new Firm { Id = Guid.NewGuid(), Name = "Guard Firm B", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow };
        var areaId = Guid.NewGuid();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(postgres.ConnectionString)
            .Options;

        await using (var seedDb = new AppDbContext(options, new StaticTenantContext(null)))
        {
            seedDb.Firms.AddRange(firmA, firmB);
            seedDb.PracticeAreas.Add(new PracticeArea
            {
                Id = areaId,
                FirmId = firmA.Id,
                Name = "Litigation",
                IsActive = true,
                SortOrder = 1,
                CreatedAt = DateTimeOffset.UtcNow,
            });
            await seedDb.SaveChangesAsync();
        }

        await using var firmBDb = new AppDbContext(options, new StaticTenantContext(firmB.Id));
        var entity = await firmBDb.PracticeAreas.IgnoreQueryFilters().SingleAsync(x => x.Id == areaId);
        entity.Name = "Tampered";

        await Assert.ThrowsAsync<InvalidOperationException>(() => firmBDb.SaveChangesAsync());
    }

    private sealed record HealthPayload(string Status);

    private sealed class StaticTenantContext(Guid? firmId) : ITenantContext
    {
        public Guid? FirmId => firmId;
        public Guid? UserId => null;
        public string? Role => null;
        public bool IsDemo => false;
        public Guid RequireFirmId() => firmId ?? throw new InvalidOperationException("No firm context.");
        public Guid RequireUserId() => throw new InvalidOperationException("No user context.");
    }
}
