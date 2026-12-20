using LexBill.Api.Common.Auth;
using LexBill.Api.Common.Errors;
using LexBill.Api.Common.Tenancy;
using LexBill.Api.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LexBill.Api.Features.Demo;

public sealed record DemoEmailListItemDto(
    Guid Id,
    Guid? InvoiceId,
    string ToEmail,
    string? ToName,
    string FromEmail,
    string? FromName,
    string Subject,
    string? RelatedEntityType,
    Guid? RelatedEntityId,
    DateTimeOffset CreatedAt);

public sealed record DemoEmailDetailDto(
    Guid Id,
    Guid? InvoiceId,
    string ToEmail,
    string? ToName,
    string FromEmail,
    string? FromName,
    string Subject,
    string HtmlBody,
    string? TextBody,
    string? RelatedEntityType,
    Guid? RelatedEntityId,
    DateTimeOffset CreatedAt);

public static class DemoOutboxEndpoints
{
    public static IEndpointRouteBuilder MapDemoOutboxEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/demo/outbox").WithTags("Demo");

        group.MapGet("/", ListDemoEmailsAsync)
            .WithName("ListDemoOutbox")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapGet("/{id:guid}", GetDemoEmailAsync)
            .WithName("GetDemoOutboxMessage")
            .RequireAuthorization(AuthPolicies.AnyMember);

        return app;
    }

    private static async Task<IResult> ListDemoEmailsAsync(
        AppDbContext db,
        ITenantContext tenantContext,
        CancellationToken ct)
    {
        var firmId = tenantContext.RequireFirmId();
        var isDemo = await db.Firms.AsNoTracking()
            .Where(f => f.Id == firmId)
            .Select(f => f.IsDemo)
            .FirstOrDefaultAsync(ct);

        if (!isDemo)
        {
            return DomainError.NotFound(
                "demo.not_demo_firm",
                "Demo outbox is only available for demo firms.").ToHttpResult();
        }

        var messages = await db.DemoEmailMessages
            .AsNoTracking()
            .OrderByDescending(m => m.CreatedAt)
            .Select(m => new DemoEmailListItemDto(
                m.Id,
                m.InvoiceId,
                m.ToEmail,
                m.ToName,
                m.FromEmail,
                m.FromName,
                m.Subject,
                m.RelatedEntityType,
                m.RelatedEntityId,
                m.CreatedAt))
            .ToListAsync(ct);

        return Results.Ok(messages);
    }

    private static async Task<IResult> GetDemoEmailAsync(
        Guid id,
        AppDbContext db,
        ITenantContext tenantContext,
        CancellationToken ct)
    {
        var firmId = tenantContext.RequireFirmId();
        var isDemo = await db.Firms.AsNoTracking()
            .Where(f => f.Id == firmId)
            .Select(f => f.IsDemo)
            .FirstOrDefaultAsync(ct);

        if (!isDemo)
        {
            return DomainError.NotFound(
                "demo.not_demo_firm",
                "Demo outbox is only available for demo firms.").ToHttpResult();
        }

        var message = await db.DemoEmailMessages
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == id, ct);

        if (message is null)
        {
            return DomainError.NotFound("demo_email.not_found", "Demo email message not found.").ToHttpResult();
        }

        return Results.Ok(new DemoEmailDetailDto(
            message.Id,
            message.InvoiceId,
            message.ToEmail,
            message.ToName,
            message.FromEmail,
            message.FromName,
            message.Subject,
            message.HtmlBody,
            message.TextBody,
            message.RelatedEntityType,
            message.RelatedEntityId,
            message.CreatedAt));
    }
}
