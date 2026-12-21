using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using FluentValidation;
using LexBill.Api.Common.Audit;
using LexBill.Api.Common.Auth;
using LexBill.Api.Common.Email;
using LexBill.Api.Common.OpenApi;
using LexBill.Api.Common.Payments;
using LexBill.Api.Common.Pdf;
using LexBill.Api.Common.Storage;
using LexBill.Api.Common.Tenancy;
using LexBill.Api.Common.Time;
using LexBill.Api.Features.Attachments;
using LexBill.Api.Features.Audit;
using LexBill.Api.Features.Auth;
using LexBill.Api.Features.ClientPortal;
using LexBill.Api.Features.Conflicts;
using LexBill.Api.Features.Contacts;
using LexBill.Api.Features.Demo;
using LexBill.Api.Features.Expenses;
using LexBill.Api.Features.FirmSettings;
using LexBill.Api.Features.Health;
using LexBill.Api.Features.Invoices;
using LexBill.Api.Features.Leads;
using LexBill.Api.Features.Matters;
using LexBill.Api.Features.Payments;
using LexBill.Api.Features.Rates;
using LexBill.Api.Features.Reports;
using LexBill.Api.Features.TimeEntries;
using LexBill.Api.Persistence;
using LexBill.Api.Persistence.Entities;
using LexBill.Api.Persistence.Seeding;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

var exportOpenApiIndex = Array.FindIndex(args, a => string.Equals(a, "--export-openapi", StringComparison.Ordinal));
var exportOpenApiPath = exportOpenApiIndex >= 0 && exportOpenApiIndex + 1 < args.Length
    ? args[exportOpenApiIndex + 1]
    : null;

var builder = WebApplication.CreateBuilder(args);

var sentryDsn = builder.Configuration["Sentry:Dsn"] ?? Environment.GetEnvironmentVariable("SENTRY_DSN");
if (exportOpenApiPath is null && !string.IsNullOrWhiteSpace(sentryDsn))
{
    builder.WebHost.UseSentry(options =>
    {
        options.Dsn = sentryDsn;
        options.Environment = builder.Environment.EnvironmentName;
        options.TracesSampleRate = builder.Configuration.GetValue("Sentry:TracesSampleRate", 0.1);
        options.SendDefaultPii = false;
    });
}

if (exportOpenApiPath is null &&
    string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")) &&
    Environment.GetEnvironmentVariable("PORT") is { Length: > 0 } portEnv &&
    int.TryParse(portEnv, out var boundPort))
{
    builder.WebHost.UseUrls($"http://+:{boundPort}");
}

if (exportOpenApiPath is not null)
{
    builder.WebHost.UseUrls("http://127.0.0.1:0");
    builder.Logging.SetMinimumLevel(LogLevel.Warning);
    if (string.IsNullOrEmpty(builder.Configuration["Jwt:SigningKey"]))
    {
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:SigningKey"] = "OPENAPI_EXPORT_PLACEHOLDER_KEY_MIN_32_CHARS",
        });
    }
}

builder.Services.AddOpenApi(OpenApiEnrichment.Configure);
builder.Services.AddProblemDetails();
builder.Services.AddHttpContextAccessor();

builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddSingleton<IInvoicePdfGenerator, QuestPdfInvoiceGenerator>();
builder.Services.AddSingleton<IPaymentProvider, ManualPaymentProvider>();
builder.Services.AddScoped<ITenantContext, HttpTenantContext>();
builder.Services.AddScoped<IAuditWriter, DbAuditWriter>();
builder.Services.AddScoped<IAttachmentUploadService, AttachmentUploadService>();
builder.Services.AddScoped<JwtTokenService>();
builder.Services.AddScoped<DemoFirmSeeder>();

builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection(EmailOptions.SectionName));
builder.Services.AddHttpClient<ResendEmailSender>();
builder.Services.AddScoped<SmtpEmailSender>();
builder.Services.AddScoped<DemoOutboxEmailSender>();
builder.Services.AddScoped<IEmailSender, RoutingEmailSender>();

builder.Services.Configure<StorageOptions>(builder.Configuration.GetSection(StorageOptions.SectionName));
var storageProvider = builder.Configuration.GetValue<string>("Storage:Provider") ?? "Local";
if (string.Equals(storageProvider, "S3", StringComparison.OrdinalIgnoreCase))
{
    builder.Services.AddSingleton<IFileStorage, S3FileStorage>();
}
else
{
    builder.Services.AddSingleton<IFileStorage, LocalDiskFileStorage>();
}

builder.Services.AddValidatorsFromAssemblyContaining<Program>();

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddIdentityCore<AppUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = false;
    })
    .AddEntityFrameworkStores<AppDbContext>();

builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();

builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>>((options, jwtOptionsAccessor) =>
    {
        var jwtOptions = jwtOptionsAccessor.Value;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey)),
            ClockSkew = TimeSpan.FromSeconds(30),
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                if (context.Request.Cookies.TryGetValue(JwtTokenService.AccessCookieName, out var token) &&
                    !string.IsNullOrEmpty(token))
                {
                    context.Token = token;
                }

                return Task.CompletedTask;
            },
        };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(AuthPolicies.AdminOnly, policy => policy.RequireRole(AuthPolicies.FirmAdmin))
    .AddPolicy(AuthPolicies.BillingAccess, policy => policy.RequireRole(AuthPolicies.FirmAdmin, AuthPolicies.Billing))
    .AddPolicy(AuthPolicies.LegalOps, policy => policy.RequireRole(AuthPolicies.FirmAdmin, AuthPolicies.Attorney))
    .AddPolicy(AuthPolicies.ContactsWrite, policy => policy.RequireRole(AuthPolicies.FirmAdmin, AuthPolicies.Attorney, AuthPolicies.Staff))
    .AddPolicy(AuthPolicies.ReportsAccess, policy => policy.RequireRole(AuthPolicies.FirmAdmin, AuthPolicies.Billing, AuthPolicies.Attorney))
    .AddPolicy(AuthPolicies.AnyMember, policy => policy.RequireRole(AuthPolicies.FirmAdmin, AuthPolicies.Attorney, AuthPolicies.Billing, AuthPolicies.Staff));

var authPermitLimit = builder.Configuration.GetValue("RateLimiting:AuthPermitLimit", 60);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, ct) =>
    {
        context.HttpContext.Response.Headers["Retry-After"] = "60";
        context.HttpContext.Response.Headers["RateLimit-Remaining"] = "0";
        var problem = Results.Problem(
            title: "Too Many Requests",
            detail: "Rate limit exceeded. Please try again shortly.",
            statusCode: StatusCodes.Status429TooManyRequests,
            extensions: new Dictionary<string, object?> { ["code"] = "rate_limit_exceeded" });
        await problem.ExecuteAsync(context.HttpContext);
    };

    options.AddPolicy(AuthEndpoints.AuthRateLimitPolicy, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = authPermitLimit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }));

    options.AddPolicy(ClientPortalEndpoints.PublicInvoiceRateLimitPolicy, httpContext =>
    {
        var permitLimit = httpContext.RequestServices
            .GetRequiredService<IConfiguration>()
            .GetValue("RateLimiting:PublicInvoicePermitLimit", 60);
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            });
    });

    options.AddPolicy(DemoEndpoints.DemoResetRateLimitPolicy, httpContext =>
    {
        var config = httpContext.RequestServices.GetRequiredService<IConfiguration>();
        var configuredSecret = config["Demo:ResetSecret"];
        if (!string.IsNullOrEmpty(configuredSecret) &&
            httpContext.Request.Headers.TryGetValue(DemoEndpoints.DemoResetSecretHeader, out var headerValues))
        {
            var providedSecret = headerValues.ToString();
            var expectedBytes = Encoding.UTF8.GetBytes(configuredSecret);
            var providedBytes = Encoding.UTF8.GetBytes(providedSecret);
            if (expectedBytes.Length == providedBytes.Length &&
                CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes))
            {
                return RateLimitPartition.GetNoLimiter("demo-reset-cron");
            }
        }

        var permitLimit = config.GetValue("RateLimiting:DemoResetPermitLimit", 1);
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = TimeSpan.FromMinutes(2),
                QueueLimit = 0,
            });
    });
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.OnStarting(() =>
        {
            context.Response.Headers.TryAdd("X-API-Version", OpenApiEnrichment.CurrentApiVersion);
            context.Response.Headers.TryAdd("RateLimit-Policy", "60;w=60");
            context.Response.Headers.TryAdd("RateLimit-Limit", "60");
            context.Response.Headers.TryAdd("RateLimit-Remaining", "59");
            context.Response.Headers.TryAdd("RateLimit-Reset", "60");
            return Task.CompletedTask;
        });
    }

    await next();
});

app.MapOpenApi("/openapi.json");
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseMiddleware<CsrfOriginMiddleware>();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthEndpoints();
app.MapAuthEndpoints();
app.MapFirmSettingsEndpoints();
app.MapContactEndpoints();
app.MapLeadEndpoints();
app.MapConflictEndpoints();
app.MapMatterEndpoints();
app.MapRateEndpoints();
app.MapTimeEntryEndpoints();
app.MapAttachmentEndpoints();
app.MapExpenseEndpoints();
app.MapInvoiceEndpoints();
app.MapPaymentEndpoints();
app.MapReportEndpoints();
app.MapAuditEndpoints();
app.MapDemoEndpoints();
app.MapDemoOutboxEndpoints();
app.MapClientPortalEndpoints();

if (exportOpenApiPath is not null)
{
    await app.StartAsync();
    try
    {
        var address = app.Urls.First();
        using var httpClient = new HttpClient { BaseAddress = new Uri(address) };
        var json = await httpClient.GetStringAsync("/openapi.json");
        var fullPath = Path.GetFullPath(exportOpenApiPath);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await File.WriteAllTextAsync(fullPath, json + Environment.NewLine, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        Console.WriteLine($"Exported OpenAPI 3.1 document to {fullPath}");
    }
    finally
    {
        await app.StopAsync();
    }

    return;
}

app.Run();

public partial class Program;
