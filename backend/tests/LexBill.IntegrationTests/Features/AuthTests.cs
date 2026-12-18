using System.Net;
using System.Net.Http.Json;
using LexBill.Api.Features.Auth;
using LexBill.Api.Persistence;
using LexBill.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LexBill.IntegrationTests.Features;

[Collection(PostgresCollection.Name)]
public sealed class AuthTests(PostgresFixture postgres) : IAsyncLifetime
{
    private LexBillWebAppFactory _factory = null!;

    public async Task InitializeAsync()
    {
        _factory = new LexBillWebAppFactory(postgres.ConnectionString);
        await _factory.EnsureMigratedAsync();
    }

    public Task DisposeAsync() => _factory.DisposeAsync().AsTask();

    [Fact]
    public async Task RegisterFirm_creates_firm_defaults_and_sets_httponly_cookies()
    {
        using var client = _factory.CreateBrowserClient();
        var email = $"admin-{Guid.NewGuid():N}@lexbill.test";

        var response = await client.PostAsJsonAsync("/api/auth/register-firm", new RegisterFirmRequest(
            FirmName: "Sterling & Partners LLP",
            FullName: "Ada Sterling",
            Email: email,
            Password: "Password123"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var setCookies = response.Headers.GetValues("Set-Cookie").ToList();
        Assert.Contains(setCookies, c => c.StartsWith("lexbill_access=", StringComparison.Ordinal) && c.Contains("httponly", StringComparison.OrdinalIgnoreCase) && c.Contains("samesite=lax", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(setCookies, c => c.StartsWith("lexbill_refresh=", StringComparison.Ordinal) && c.Contains("httponly", StringComparison.OrdinalIgnoreCase) && c.Contains("samesite=lax", StringComparison.OrdinalIgnoreCase));

        var payload = await response.Content.ReadFromJsonAsync<AuthUserResponse>();
        Assert.NotNull(payload);
        Assert.Equal(email, payload.Email);
        Assert.Equal("FirmAdmin", payload.Role);
        Assert.Equal("Sterling & Partners LLP", payload.Firm.Name);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var practiceAreaCount = await db.PracticeAreas.IgnoreQueryFilters().CountAsync(x => x.FirmId == payload.Firm.Id);
        var leadStageCount = await db.LeadStages.IgnoreQueryFilters().CountAsync(x => x.FirmId == payload.Firm.Id);

        Assert.True(practiceAreaCount >= 4);
        Assert.True(leadStageCount >= 4);
    }

    [Fact]
    public async Task RegisterFirm_rejects_duplicate_email_with_409()
    {
        using var client = _factory.CreateBrowserClient();
        var email = $"dup-{Guid.NewGuid():N}@lexbill.test";

        var first = await client.PostAsJsonAsync("/api/auth/register-firm", new RegisterFirmRequest(
            "First Firm LLP", "First Admin", email, "Password123"));
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await client.PostAsJsonAsync("/api/auth/register-firm", new RegisterFirmRequest(
            "Second Firm LLP", "Second Admin", email, "Password123"));
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Login_returns_401_for_invalid_password()
    {
        using var client = _factory.CreateBrowserClient();
        var email = $"login-{Guid.NewGuid():N}@lexbill.test";

        var reg = await client.PostAsJsonAsync("/api/auth/register-firm", new RegisterFirmRequest(
            "Login Firm LLP", "Login Admin", email, "Password123"));
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);

        using var freshClient = _factory.CreateBrowserClient();
        var badLogin = await freshClient.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "WrongPassword999"));
        Assert.Equal(HttpStatusCode.Unauthorized, badLogin.StatusCode);

        var goodLogin = await freshClient.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "Password123"));
        Assert.Equal(HttpStatusCode.OK, goodLogin.StatusCode);
    }

    [Fact]
    public async Task Refresh_rotates_token_and_rejects_reused_token()
    {
        using var rawClient = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("http://localhost"),
            HandleCookies = false,
            AllowAutoRedirect = false,
        });
        rawClient.DefaultRequestHeaders.Add("Origin", LexBillWebAppFactory.TestOrigin);

        var email = $"refresh-{Guid.NewGuid():N}@lexbill.test";
        var reg = await rawClient.PostAsJsonAsync("/api/auth/register-firm", new RegisterFirmRequest(
            "Refresh Firm LLP", "Refresh Admin", email, "Password123"));
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);

        var initialRefreshCookie = ExtractCookiePair(reg, "lexbill_refresh");
        Assert.NotNull(initialRefreshCookie);

        // First refresh succeeds and rotates the refresh cookie.
        using var refreshReq1 = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        refreshReq1.Headers.Add("Cookie", initialRefreshCookie);
        var refreshRes1 = await rawClient.SendAsync(refreshReq1);
        Assert.Equal(HttpStatusCode.OK, refreshRes1.StatusCode);

        var rotatedRefreshCookie = ExtractCookiePair(refreshRes1, "lexbill_refresh");
        Assert.NotNull(rotatedRefreshCookie);
        Assert.NotEqual(initialRefreshCookie, rotatedRefreshCookie);

        // Reusing the old refresh token fails with 401 and revokes the entire token family.
        using var reuseReq = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        reuseReq.Headers.Add("Cookie", initialRefreshCookie);
        var reuseRes = await rawClient.SendAsync(reuseReq);
        Assert.Equal(HttpStatusCode.Unauthorized, reuseRes.StatusCode);

        // Because the token family was revoked on reuse, the rotated token is now also rejected.
        using var afterRevokeReq = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        afterRevokeReq.Headers.Add("Cookie", rotatedRefreshCookie);
        var afterRevokeRes = await rawClient.SendAsync(afterRevokeReq);
        Assert.Equal(HttpStatusCode.Unauthorized, afterRevokeRes.StatusCode);
    }

    [Fact]
    public async Task Me_returns_401_when_unauthenticated_and_200_when_authenticated()
    {
        using var client = _factory.CreateBrowserClient();

        var unauth = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);

        var email = $"me-{Guid.NewGuid():N}@lexbill.test";
        var reg = await client.PostAsJsonAsync("/api/auth/register-firm", new RegisterFirmRequest(
            "Me Firm LLP", "Me Admin", email, "Password123"));
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);

        var auth = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, auth.StatusCode);
        var me = await auth.Content.ReadFromJsonAsync<AuthUserResponse>();
        Assert.NotNull(me);
        Assert.Equal(email, me.Email);
        Assert.Equal("Me Firm LLP", me.Firm.Name);

        var logout = await client.PostAsync("/api/auth/logout", content: null);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        var afterLogout = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, afterLogout.StatusCode);
    }

    [Fact]
    public async Task State_changing_request_with_disallowed_origin_returns_403()
    {
        using var client = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("http://localhost"),
            HandleCookies = true,
        });
        client.DefaultRequestHeaders.Add("Origin", "https://evil.example");

        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("nobody@lexbill.test", "Password123"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static string? ExtractCookiePair(HttpResponseMessage response, string cookieName)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var values))
        {
            return null;
        }

        foreach (var header in values)
        {
            var firstSegment = header.Split(';', 2)[0].Trim();
            if (firstSegment.StartsWith($"{cookieName}=", StringComparison.Ordinal))
            {
                return firstSegment;
            }
        }

        return null;
    }
}
