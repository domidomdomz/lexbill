using FluentValidation;
using LexBill.Api.Common.Audit;
using LexBill.Api.Common.Auth;
using LexBill.Api.Common.Errors;
using LexBill.Api.Common.Tenancy;
using LexBill.Api.Common.Time;
using LexBill.Api.Domain.Billing;
using LexBill.Api.Persistence;
using LexBill.Api.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace LexBill.Api.Features.Rates;

public static class RateEndpoints
{
    public static IEndpointRouteBuilder MapRateEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/rates").WithTags("Rates");

        group.MapGet("/", ListRateCardsAsync)
            .WithName("ListRateCards")
            .RequireAuthorization(AuthPolicies.BillingAccess);

        group.MapGet("/effective", ResolveEffectiveRateAsync)
            .WithName("ResolveEffectiveRate")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapGet("/{id:guid}", GetRateCardAsync)
            .WithName("GetRateCard")
            .RequireAuthorization(AuthPolicies.BillingAccess);

        group.MapPost("/", CreateRateCardAsync)
            .WithName("CreateRateCard")
            .RequireAuthorization(AuthPolicies.BillingAccess);

        group.MapPut("/{id:guid}", UpdateRateCardAsync)
            .WithName("UpdateRateCard")
            .RequireAuthorization(AuthPolicies.BillingAccess);

        group.MapDelete("/{id:guid}", DeleteRateCardAsync)
            .WithName("DeleteRateCard")
            .RequireAuthorization(AuthPolicies.BillingAccess);

        return app;
    }

    private static async Task<IResult> ListRateCardsAsync(
        AppDbContext db,
        Guid? matterId,
        Guid? userId,
        string? scope,
        DateOnly? activeOn,
        CancellationToken ct)
    {
        IQueryable<RateCard> query = db.RateCards.AsNoTracking();

        if (matterId.HasValue)
        {
            query = query.Where(r => r.MatterId == matterId.Value);
        }

        if (userId.HasValue)
        {
            query = query.Where(r => r.UserId == userId.Value);
        }

        if (!string.IsNullOrWhiteSpace(scope))
        {
            if (!Enum.TryParse<RateScope>(scope.Trim(), ignoreCase: true, out var parsedScope))
            {
                return DomainError.Validation(
                    "Invalid scope filter.",
                    new Dictionary<string, string[]>
                    {
                        ["scope"] = ["Scope must be FirmDefault, UserDefault, MatterDefault, or MatterUserOverride."],
                    })
                    .ToHttpResult();
            }

            query = parsedScope switch
            {
                RateScope.FirmDefault => query.Where(r => r.MatterId == null && r.UserId == null),
                RateScope.UserDefault => query.Where(r => r.MatterId == null && r.UserId != null),
                RateScope.MatterDefault => query.Where(r => r.MatterId != null && r.UserId == null),
                RateScope.MatterUserOverride => query.Where(r => r.MatterId != null && r.UserId != null),
                _ => query,
            };
        }

        if (activeOn.HasValue)
        {
            var date = activeOn.Value;
            query = query.Where(r => r.EffectiveFrom <= date && (r.EffectiveTo == null || r.EffectiveTo >= date));
        }

        var items = await query
            .Include(r => r.Matter)
            .Include(r => r.User)
            .OrderByDescending(r => r.EffectiveFrom)
            .ThenByDescending(r => r.CreatedAt)
            .ToListAsync(ct);

        return Results.Ok(items.Select(ToDto).ToList());
    }

    private static async Task<IResult> GetRateCardAsync(
        Guid id,
        AppDbContext db,
        CancellationToken ct)
    {
        var rateCard = await db.RateCards
            .AsNoTracking()
            .Include(r => r.Matter)
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.Id == id, ct);

        if (rateCard is null)
        {
            return DomainError.NotFound("rate.not_found", "Rate card not found.").ToHttpResult();
        }

        return Results.Ok(ToDto(rateCard));
    }

    private static async Task<IResult> CreateRateCardAsync(
        UpsertRateCardRequest request,
        IValidator<UpsertRateCardRequest> validator,
        AppDbContext db,
        ITenantContext tenantContext,
        IClock clock,
        IAuditWriter audit,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return DomainError.Validation(
                "Invalid rate card payload.",
                new Dictionary<string, string[]>(validation.ToDictionary())).ToHttpResult();
        }

        var firmId = tenantContext.RequireFirmId();
        var refError = await ValidateReferencesAsync(db, firmId, request.MatterId, request.UserId, ct);
        if (refError is not null)
        {
            return refError;
        }

        var now = clock.UtcNow;
        var rateCard = new RateCard
        {
            Id = Guid.NewGuid(),
            FirmId = firmId,
            MatterId = request.MatterId,
            UserId = request.UserId,
            HourlyRate = Money.RoundStorage(request.HourlyRate),
            EffectiveFrom = request.EffectiveFrom,
            EffectiveTo = request.EffectiveTo,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            CreatedAt = now,
            UpdatedAt = now,
        };

        db.RateCards.Add(rateCard);
        await db.SaveChangesAsync(ct);

        await audit.WriteAsync(
            new AuditEvent(
                "rate_card.created",
                nameof(RateCard),
                rateCard.Id,
                new { Scope = ComputeScope(rateCard.MatterId, rateCard.UserId).ToString(), rateCard.HourlyRate }),
            ct);

        var loaded = await db.RateCards
            .AsNoTracking()
            .Include(r => r.Matter)
            .Include(r => r.User)
            .FirstAsync(r => r.Id == rateCard.Id, ct);

        return Results.Created($"/api/rates/{rateCard.Id}", ToDto(loaded));
    }

    private static async Task<IResult> UpdateRateCardAsync(
        Guid id,
        UpsertRateCardRequest request,
        IValidator<UpsertRateCardRequest> validator,
        AppDbContext db,
        ITenantContext tenantContext,
        IClock clock,
        IAuditWriter audit,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return DomainError.Validation(
                "Invalid rate card payload.",
                new Dictionary<string, string[]>(validation.ToDictionary())).ToHttpResult();
        }

        var rateCard = await db.RateCards.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (rateCard is null)
        {
            return DomainError.NotFound("rate.not_found", "Rate card not found.").ToHttpResult();
        }

        var firmId = tenantContext.RequireFirmId();
        var refError = await ValidateReferencesAsync(db, firmId, request.MatterId, request.UserId, ct);
        if (refError is not null)
        {
            return refError;
        }

        rateCard.MatterId = request.MatterId;
        rateCard.UserId = request.UserId;
        rateCard.HourlyRate = Money.RoundStorage(request.HourlyRate);
        rateCard.EffectiveFrom = request.EffectiveFrom;
        rateCard.EffectiveTo = request.EffectiveTo;
        rateCard.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        rateCard.UpdatedAt = clock.UtcNow;

        await db.SaveChangesAsync(ct);

        await audit.WriteAsync(
            new AuditEvent(
                "rate_card.updated",
                nameof(RateCard),
                rateCard.Id,
                new { Scope = ComputeScope(rateCard.MatterId, rateCard.UserId).ToString(), rateCard.HourlyRate }),
            ct);

        var loaded = await db.RateCards
            .AsNoTracking()
            .Include(r => r.Matter)
            .Include(r => r.User)
            .FirstAsync(r => r.Id == rateCard.Id, ct);

        return Results.Ok(ToDto(loaded));
    }

    private static async Task<IResult> DeleteRateCardAsync(
        Guid id,
        AppDbContext db,
        ITenantContext tenantContext,
        IAuditWriter audit,
        CancellationToken ct)
    {
        var rateCard = await db.RateCards.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (rateCard is null)
        {
            return DomainError.NotFound("rate.not_found", "Rate card not found.").ToHttpResult();
        }

        db.RateCards.Remove(rateCard);
        await db.SaveChangesAsync(ct);

        await audit.WriteAsync(
            new AuditEvent("rate_card.deleted", nameof(RateCard), id),
            ct);

        return Results.NoContent();
    }

    private static async Task<IResult> ResolveEffectiveRateAsync(
        Guid matterId,
        Guid? userId,
        DateOnly? asOf,
        AppDbContext db,
        ITenantContext tenantContext,
        IClock clock,
        CancellationToken ct)
    {
        var firmId = tenantContext.RequireFirmId();
        var targetUserId = userId ?? tenantContext.UserId;
        if (targetUserId is null)
        {
            return DomainError.Validation(
                "UserId is required.",
                new Dictionary<string, string[]> { ["userId"] = ["A valid userId is required."] })
                .ToHttpResult();
        }

        var matterExists = await db.Matters.AsNoTracking().AnyAsync(m => m.Id == matterId, ct);
        if (!matterExists)
        {
            return DomainError.NotFound("matter.not_found", "Matter not found.").ToHttpResult();
        }

        var userExists = await db.Users.AsNoTracking().AnyAsync(u => u.Id == targetUserId.Value && u.FirmId == firmId, ct);
        if (!userExists)
        {
            return DomainError.NotFound("user.not_found", "User not found.").ToHttpResult();
        }

        var asOfDate = asOf ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        var candidates = await db.RateCards
            .AsNoTracking()
            .Where(r =>
                (r.MatterId == null || r.MatterId == matterId) &&
                (r.UserId == null || r.UserId == targetUserId.Value))
            .Select(r => new RateCandidate(
                r.Id,
                r.HourlyRate,
                r.MatterId,
                r.UserId,
                r.EffectiveFrom,
                r.EffectiveTo))
            .ToListAsync(ct);

        var resolved = RateResolver.Resolve(candidates, matterId, targetUserId.Value, asOfDate);
        if (!resolved.IsSuccess)
        {
            return resolved.Error!.ToHttpResult();
        }

        return Results.Ok(new EffectiveRateResponse(
            resolved.Value!.RateCardId,
            resolved.Value.HourlyRate,
            resolved.Value.Scope.ToString(),
            matterId,
            targetUserId.Value,
            asOfDate));
    }

    private static async Task<IResult?> ValidateReferencesAsync(
        AppDbContext db,
        Guid firmId,
        Guid? matterId,
        Guid? userId,
        CancellationToken ct)
    {
        if (matterId.HasValue)
        {
            var matterExists = await db.Matters.AsNoTracking().AnyAsync(m => m.Id == matterId.Value, ct);
            if (!matterExists)
            {
                return DomainError.NotFound("matter.not_found", "Matter not found.").ToHttpResult();
            }
        }

        if (userId.HasValue)
        {
            var userExists = await db.Users.AsNoTracking().AnyAsync(u => u.Id == userId.Value && u.FirmId == firmId, ct);
            if (!userExists)
            {
                return DomainError.NotFound("user.not_found", "User not found.").ToHttpResult();
            }
        }

        return null;
    }

    private static RateScope ComputeScope(Guid? matterId, Guid? userId) => (matterId, userId) switch
    {
        (not null, not null) => RateScope.MatterUserOverride,
        (not null, null) => RateScope.MatterDefault,
        (null, not null) => RateScope.UserDefault,
        (null, null) => RateScope.FirmDefault,
    };

    private static RateCardDto ToDto(RateCard r) => new(
        r.Id,
        ComputeScope(r.MatterId, r.UserId).ToString(),
        r.MatterId,
        r.Matter?.Code,
        r.Matter?.Title,
        r.UserId,
        r.User?.FullName,
        r.HourlyRate,
        r.EffectiveFrom,
        r.EffectiveTo,
        r.Notes,
        r.CreatedAt,
        r.UpdatedAt);
}
