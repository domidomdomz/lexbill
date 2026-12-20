using LexBill.Api.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LexBill.IntegrationTests.Infrastructure;

public sealed class LexBillWebAppFactory(string connectionString) : WebApplicationFactory<Program>
{
    public const string TestOrigin = "http://localhost:4200";
    public const string TestSigningKey = "TEST_ONLY_JWT_SIGNING_KEY_MIN_32_CHARS_LONG_2026!";

    private readonly string _storageRoot = Path.Combine(Path.GetTempPath(), "lexbill-tests", Guid.NewGuid().ToString("N"));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = connectionString,
                ["Jwt:Issuer"] = "lexbill-test",
                ["Jwt:Audience"] = "lexbill-web-test",
                ["Jwt:SigningKey"] = TestSigningKey,
                ["Cors:AllowedOrigins:0"] = TestOrigin,
                ["Storage:Provider"] = "Local",
                ["Storage:LocalRootPath"] = _storageRoot,
            });
        });
    }

    public async Task EnsureMigratedAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();
    }

    public HttpClient CreateBrowserClient()
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("http://localhost"),
            HandleCookies = true,
            AllowAutoRedirect = false,
        });
        client.DefaultRequestHeaders.Add("Origin", TestOrigin);
        return client;
    }
}
