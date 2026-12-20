using LexBill.Api.Common.Auth;
using LexBill.Api.Common.Errors;
using LexBill.Api.Persistence;
using LexBill.Api.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace LexBill.Api.Features.Audit;

public static class AuditEndpoints
{
    public static IEndpointRouteBuilder MapAuditEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/audit")
            .WithTags("Audit")
            .RequireAuthorization(AuthPolicies.AdminOnly);

        group.MapGet("/", ListAuditEntriesAsync)
            .WithName("ListAuditEntries");

        return app;
    }

    private static async Task<IResult> ListAuditEntriesAsync(
        AppDbContext db,
        string? action,
        string? entityType,
        Guid? entityId,
        Guid? actorUserId,
        string? q,
        DateTimeOffset? from,
        DateTimeOffset? to,
        int page = 1,
        int pageSize = 25,
        CancellationToken ct = default)
    {
        if (from.HasValue && to.HasValue && from.Value > to.Value)
        {
            return DomainError.Validation(
                "One or more validation errors occurred.",
                new Dictionary<string, string[]>
                {
                    ["from"] = ["Start date must be on or before end date."],
                }).ToHttpResult();
        }

        var normalizedPage = Math.Max(1, page);
        var normalizedPageSize = Math.Clamp(pageSize, 1, 100);

        IQueryable<AuditEntry> query = db.AuditEntries.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(action))
        {
            var actionPattern = $"%{action.Trim()}%";
            query = query.Where(e => EF.Functions.ILike(e.Action, actionPattern));
        }

        if (!string.IsNullOrWhiteSpace(entityType))
        {
            var trimmedEntityType = entityType.Trim();
            query = query.Where(e => EF.Functions.ILike(e.EntityType, trimmedEntityType));
        }

        if (entityId.HasValue)
        {
            query = query.Where(e => e.EntityId == entityId.Value);
        }

        if (actorUserId.HasValue)
        {
            query = query.Where(e => e.ActorUserId == actorUserId.Value);
        }

        if (from.HasValue)
        {
            query = query.Where(e => e.OccurredAt >= from.Value);
        }

        if (to.HasValue)
        {
            query = query.Where(e => e.OccurredAt <= to.Value);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var pattern = $"%{q.Trim()}%";
            query = query.Where(e =>
                EF.Functions.ILike(e.Action, pattern) ||
                EF.Functions.ILike(e.EntityType, pattern) ||
                (e.ActorRole != null && EF.Functions.ILike(e.ActorRole, pattern)) ||
                (e.ActorUser != null && (
                    EF.Functions.ILike(e.ActorUser.FullName, pattern) ||
                    (e.ActorUser.Email != null && EF.Functions.ILike(e.ActorUser.Email, pattern)))) ||
                (e.MetadataJson != null && EF.Functions.ILike(e.MetadataJson, pattern)));
        }

        var totalCount = await query.CountAsync(ct);
        var totalPages = totalCount == 0
            ? 0
            : (int)Math.Ceiling(totalCount / (double)normalizedPageSize);

        var items = await query
            .OrderByDescending(e => e.OccurredAt)
            .ThenByDescending(e => e.Id)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .Select(e => new AuditEntryDto(
                e.Id,
                e.ActorUserId,
                e.ActorUser != null ? e.ActorUser.FullName : null,
                e.ActorUser != null ? e.ActorUser.Email : null,
                e.ActorRole,
                e.Action,
                e.EntityType,
                e.EntityId,
                e.MetadataJson,
                e.OccurredAt))
            .ToListAsync(ct);

        return Results.Ok(new PagedAuditEntriesResponse(
            Items: items,
            Page: normalizedPage,
            PageSize: normalizedPageSize,
            TotalCount: totalCount,
            TotalPages: totalPages));
    }
}
