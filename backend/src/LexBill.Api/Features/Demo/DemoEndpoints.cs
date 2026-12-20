using LexBill.Api.Common.Auth;
using LexBill.Api.Common.Time;
using LexBill.Api.Domain.Billing;
using LexBill.Api.Persistence;
using LexBill.Api.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;

namespace LexBill.Api.Features.Demo;

public sealed record DemoRoleOptionDto(
    string Role,
    string FullName,
    string Email,
    string Description);

public sealed record DemoCountsDto(
    int Contacts,
    int Leads,
    int Matters,
    int Invoices,
    int Payments);

public sealed record DemoSummaryResponse(
    Guid FirmId,
    string FirmName,
    string AccentColorHex,
    string CurrencyCode,
    IReadOnlyList<DemoRoleOptionDto> AvailableRoles,
    DemoCountsDto Counts,
    string? SampleInvoicePublicToken);

public sealed record DemoResetResponse(
    Guid FirmId,
    string FirmName,
    DateTimeOffset ResetAt,
    string Message);

public static class DemoEndpoints
{
    public const string DemoResetRateLimitPolicy = "demo-reset";
    public const string DemoResetSecretHeader = "X-Demo-Reset-Secret";

    public static IEndpointRouteBuilder MapDemoEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/demo/reset", ResetDemoAsync)
            .WithTags("Demo")
            .WithName("ResetDemoFirm")
            .AllowAnonymous()
            .RequireRateLimiting(DemoResetRateLimitPolicy);

        app.MapGet("/api/public/demo-summary", GetDemoSummaryAsync)
            .WithTags("Demo")
            .WithName("GetPublicDemoSummary")
            .AllowAnonymous();

        return app;
    }

    private static async Task<IResult> ResetDemoAsync(
        DemoFirmSeeder seeder,
        IClock clock,
        CancellationToken ct)
    {
        var firmId = await seeder.ResetAsync(ct);

        return Results.Ok(new DemoResetResponse(
            FirmId: firmId,
            FirmName: DemoFirmSeeder.DemoFirmName,
            ResetAt: clock.UtcNow,
            Message: "Demo firm has been restored to its clean seed snapshot."));
    }

    private static async Task<IResult> GetDemoSummaryAsync(
        DemoFirmSeeder seeder,
        AppDbContext db,
        CancellationToken ct)
    {
        var firmId = await seeder.SeedIfMissingAsync(ct);

        var firm = await db.Firms.AsNoTracking()
            .SingleAsync(f => f.Id == firmId, ct);

        var contactsCount = await db.Contacts.IgnoreQueryFilters().CountAsync(c => c.FirmId == firmId, ct);
        var leadsCount = await db.Leads.IgnoreQueryFilters().CountAsync(l => l.FirmId == firmId, ct);
        var mattersCount = await db.Matters.IgnoreQueryFilters().CountAsync(m => m.FirmId == firmId, ct);
        var invoicesCount = await db.Invoices.IgnoreQueryFilters().CountAsync(i => i.FirmId == firmId, ct);
        var paymentsCount = await db.Payments.IgnoreQueryFilters().CountAsync(p => p.FirmId == firmId, ct);

        var sampleToken = await db.Invoices.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(i => i.FirmId == firmId && i.PublicToken != null && i.Status != InvoiceStatus.Draft)
            .OrderByDescending(i => i.IssueDate)
            .Select(i => i.PublicToken)
            .FirstOrDefaultAsync(ct);

        var demoUsers = await db.Users.AsNoTracking()
            .Where(u => u.FirmId == firmId && u.IsActive)
            .ToListAsync(ct);

        var roles = new List<DemoRoleOptionDto>();
        AddRoleOption(roles, demoUsers, AuthPolicies.FirmAdmin, "Full access: firm settings, users, billing, reports, and audit log.");
        AddRoleOption(roles, demoUsers, AuthPolicies.Attorney, "Matters, leads, conflict checks, time & expense tracking, and own-matter reports.");
        AddRoleOption(roles, demoUsers, AuthPolicies.Billing, "Invoicing, PDFs, demo outbox, payments, and financial reports.");

        return Results.Ok(new DemoSummaryResponse(
            FirmId: firm.Id,
            FirmName: firm.Name,
            AccentColorHex: firm.AccentColorHex,
            CurrencyCode: firm.CurrencyCode,
            AvailableRoles: roles,
            Counts: new DemoCountsDto(
                Contacts: contactsCount,
                Leads: leadsCount,
                Matters: mattersCount,
                Invoices: invoicesCount,
                Payments: paymentsCount),
            SampleInvoicePublicToken: sampleToken));
    }

    private static void AddRoleOption(
        List<DemoRoleOptionDto> roles,
        IReadOnlyList<Persistence.Entities.AppUser> users,
        string role,
        string description)
    {
        var user = users.FirstOrDefault(u => u.Role == role);
        if (user is not null)
        {
            roles.Add(new DemoRoleOptionDto(role, user.FullName, user.Email ?? string.Empty, description));
        }
    }
}
