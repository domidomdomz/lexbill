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

namespace LexBill.Api.Features.TimeEntries;

public static class TimeEntryEndpoints
{
    public static IEndpointRouteBuilder MapTimeEntryEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/time-entries").WithTags("TimeEntries");

        group.MapGet("/", ListTimeEntriesAsync)
            .WithName("ListTimeEntries")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapGet("/{id:guid}", GetTimeEntryAsync)
            .WithName("GetTimeEntry")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapPost("/", CreateTimeEntryAsync)
            .WithName("CreateTimeEntry")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapPut("/{id:guid}", UpdateTimeEntryAsync)
            .WithName("UpdateTimeEntry")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapDelete("/{id:guid}", DeleteTimeEntryAsync)
            .WithName("DeleteTimeEntry")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapGet("/timer/active", GetActiveTimerAsync)
            .WithName("GetActiveTimer")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapPost("/timer/start", StartTimerAsync)
            .WithName("StartTimer")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapPost("/timer/stop", StopTimerAsync)
            .WithName("StopTimer")
            .RequireAuthorization(AuthPolicies.AnyMember);

        return app;
    }

    private static async Task<IResult> ListTimeEntriesAsync(
        AppDbContext db,
        Guid? matterId,
        Guid? userId,
        bool? billableOnly,
        bool? unbilledOnly,
        DateOnly? from,
        DateOnly? to,
        CancellationToken ct)
    {
        IQueryable<TimeEntry> query = db.TimeEntries.AsNoTracking();

        if (matterId.HasValue)
        {
            query = query.Where(t => t.MatterId == matterId.Value);
        }

        if (userId.HasValue)
        {
            query = query.Where(t => t.UserId == userId.Value);
        }

        if (billableOnly == true)
        {
            query = query.Where(t => t.IsBillable);
        }

        if (unbilledOnly == true)
        {
            query = query.Where(t => t.InvoiceLineId == null);
        }

        if (from.HasValue)
        {
            query = query.Where(t => t.EntryDate >= from.Value);
        }

        if (to.HasValue)
        {
            query = query.Where(t => t.EntryDate <= to.Value);
        }

        var items = await query
            .Include(t => t.Matter)
            .Include(t => t.User)
            .OrderByDescending(t => t.EntryDate)
            .ThenByDescending(t => t.CreatedAt)
            .ToListAsync(ct);

        return Results.Ok(items.Select(ToDto).ToList());
    }

    private static async Task<IResult> GetTimeEntryAsync(
        Guid id,
        AppDbContext db,
        CancellationToken ct)
    {
        var entry = await db.TimeEntries
            .AsNoTracking()
            .Include(t => t.Matter)
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.Id == id, ct);

        if (entry is null)
        {
            return DomainError.NotFound("time_entry.not_found", "Time entry not found.").ToHttpResult();
        }

        return Results.Ok(ToDto(entry));
    }

    private static async Task<IResult> CreateTimeEntryAsync(
        CreateTimeEntryRequest request,
        IValidator<CreateTimeEntryRequest> validator,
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
                "Invalid time entry payload.",
                new Dictionary<string, string[]>(validation.ToDictionary())).ToHttpResult();
        }

        var firmId = tenantContext.RequireFirmId();
        var currentUserId = tenantContext.RequireUserId();
        var targetUserId = request.UserId ?? currentUserId;

        if (targetUserId != currentUserId && !HasBillingAccess(tenantContext.Role))
        {
            return DomainError.Forbidden(
                "time_entry.forbidden",
                "Only FirmAdmin or Billing users can log time on behalf of another user.").ToHttpResult();
        }

        var matterExists = await db.Matters.AsNoTracking().AnyAsync(m => m.Id == request.MatterId, ct);
        if (!matterExists)
        {
            return DomainError.NotFound("matter.not_found", "Matter not found.").ToHttpResult();
        }

        var userExists = await db.Users.AsNoTracking().AnyAsync(u => u.Id == targetUserId && u.FirmId == firmId, ct);
        if (!userExists)
        {
            return DomainError.NotFound("user.not_found", "User not found.").ToHttpResult();
        }

        var firm = await db.Firms.AsNoTracking().FirstAsync(f => f.Id == firmId, ct);
        var roundedHours = TimeRounding.RoundUpHours(request.Hours, firm.TimeIncrementHours);

        var hourlyRate = 0m;
        var amount = 0m;
        if (request.IsBillable)
        {
            var rateResult = await ResolveRateAsync(db, request.MatterId, targetUserId, request.EntryDate, ct);
            if (!rateResult.IsSuccess)
            {
                return rateResult.Error!.ToHttpResult();
            }

            hourlyRate = rateResult.Value!.HourlyRate;
            amount = TimeRounding.CalculateBillableAmount(roundedHours, hourlyRate);
        }

        var now = clock.UtcNow;
        var entry = new TimeEntry
        {
            Id = Guid.NewGuid(),
            FirmId = firmId,
            MatterId = request.MatterId,
            UserId = targetUserId,
            EntryDate = request.EntryDate,
            Description = request.Description.Trim(),
            RawHours = Math.Round(request.Hours, 2, MidpointRounding.AwayFromZero),
            RoundedHours = roundedHours,
            HourlyRate = hourlyRate,
            Amount = amount,
            IsBillable = request.IsBillable,
            CreatedAt = now,
            UpdatedAt = now,
        };

        db.TimeEntries.Add(entry);
        await db.SaveChangesAsync(ct);

        await audit.WriteAsync(
            new AuditEvent(
                "time_entry.created",
                nameof(TimeEntry),
                entry.Id,
                new { entry.MatterId, entry.UserId, entry.RoundedHours, entry.HourlyRate, entry.Amount }),
            ct);

        var loaded = await LoadDtoAsync(db, entry.Id, ct);
        return Results.Created($"/api/time-entries/{entry.Id}", loaded);
    }

    private static async Task<IResult> UpdateTimeEntryAsync(
        Guid id,
        UpdateTimeEntryRequest request,
        IValidator<UpdateTimeEntryRequest> validator,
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
                "Invalid time entry payload.",
                new Dictionary<string, string[]>(validation.ToDictionary())).ToHttpResult();
        }

        var entry = await db.TimeEntries.FirstOrDefaultAsync(t => t.Id == id, ct);
        if (entry is null)
        {
            return DomainError.NotFound("time_entry.not_found", "Time entry not found.").ToHttpResult();
        }

        if (entry.InvoiceLineId.HasValue)
        {
            return DomainError.Conflict(
                "time_entry.already_billed",
                "Billed time entries cannot be edited.").ToHttpResult();
        }

        if (entry.IsRunning)
        {
            return DomainError.Conflict(
                "timer.still_running",
                "Stop the running timer before editing this time entry.").ToHttpResult();
        }

        var currentUserId = tenantContext.RequireUserId();
        if (entry.UserId != currentUserId && !HasBillingAccess(tenantContext.Role))
        {
            return DomainError.Forbidden(
                "time_entry.forbidden",
                "You can only edit your own unbilled time entries.").ToHttpResult();
        }

        var matterExists = await db.Matters.AsNoTracking().AnyAsync(m => m.Id == request.MatterId, ct);
        if (!matterExists)
        {
            return DomainError.NotFound("matter.not_found", "Matter not found.").ToHttpResult();
        }

        var firmId = tenantContext.RequireFirmId();
        var firm = await db.Firms.AsNoTracking().FirstAsync(f => f.Id == firmId, ct);
        var roundedHours = TimeRounding.RoundUpHours(request.Hours, firm.TimeIncrementHours);

        var hourlyRate = 0m;
        var amount = 0m;
        if (request.IsBillable)
        {
            var rateResult = await ResolveRateAsync(db, request.MatterId, entry.UserId, request.EntryDate, ct);
            if (!rateResult.IsSuccess)
            {
                return rateResult.Error!.ToHttpResult();
            }

            hourlyRate = rateResult.Value!.HourlyRate;
            amount = TimeRounding.CalculateBillableAmount(roundedHours, hourlyRate);
        }

        entry.MatterId = request.MatterId;
        entry.EntryDate = request.EntryDate;
        entry.Description = request.Description.Trim();
        entry.RawHours = Math.Round(request.Hours, 2, MidpointRounding.AwayFromZero);
        entry.RoundedHours = roundedHours;
        entry.HourlyRate = hourlyRate;
        entry.Amount = amount;
        entry.IsBillable = request.IsBillable;
        entry.UpdatedAt = clock.UtcNow;

        await db.SaveChangesAsync(ct);

        await audit.WriteAsync(
            new AuditEvent(
                "time_entry.updated",
                nameof(TimeEntry),
                entry.Id,
                new { entry.MatterId, entry.RoundedHours, entry.HourlyRate, entry.Amount }),
            ct);

        var loaded = await LoadDtoAsync(db, entry.Id, ct);
        return Results.Ok(loaded);
    }

    private static async Task<IResult> DeleteTimeEntryAsync(
        Guid id,
        AppDbContext db,
        ITenantContext tenantContext,
        IAuditWriter audit,
        CancellationToken ct)
    {
        var entry = await db.TimeEntries.FirstOrDefaultAsync(t => t.Id == id, ct);
        if (entry is null)
        {
            return DomainError.NotFound("time_entry.not_found", "Time entry not found.").ToHttpResult();
        }

        if (entry.InvoiceLineId.HasValue)
        {
            return DomainError.Conflict(
                "time_entry.already_billed",
                "Billed time entries cannot be deleted.").ToHttpResult();
        }

        var currentUserId = tenantContext.RequireUserId();
        if (entry.UserId != currentUserId && !HasBillingAccess(tenantContext.Role))
        {
            return DomainError.Forbidden(
                "time_entry.forbidden",
                "You can only delete your own unbilled time entries.").ToHttpResult();
        }

        db.TimeEntries.Remove(entry);
        await db.SaveChangesAsync(ct);

        await audit.WriteAsync(
            new AuditEvent("time_entry.deleted", nameof(TimeEntry), id),
            ct);

        return Results.NoContent();
    }

    private static async Task<IResult> GetActiveTimerAsync(
        AppDbContext db,
        ITenantContext tenantContext,
        CancellationToken ct)
    {
        var currentUserId = tenantContext.RequireUserId();
        var active = await db.TimeEntries
            .AsNoTracking()
            .Include(t => t.Matter)
            .Include(t => t.User)
            .FirstOrDefaultAsync(
                t => t.UserId == currentUserId && t.TimerStartedAt != null && t.TimerStoppedAt == null,
                ct);

        return active is null ? Results.NoContent() : Results.Ok(ToDto(active));
    }

    private static async Task<IResult> StartTimerAsync(
        StartTimerRequest request,
        IValidator<StartTimerRequest> validator,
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
                "Invalid start timer payload.",
                new Dictionary<string, string[]>(validation.ToDictionary())).ToHttpResult();
        }

        var firmId = tenantContext.RequireFirmId();
        var currentUserId = tenantContext.RequireUserId();

        var matterExists = await db.Matters.AsNoTracking().AnyAsync(m => m.Id == request.MatterId, ct);
        if (!matterExists)
        {
            return DomainError.NotFound("matter.not_found", "Matter not found.").ToHttpResult();
        }

        var hasRunning = await db.TimeEntries
            .AsNoTracking()
            .AnyAsync(t => t.UserId == currentUserId && t.TimerStartedAt != null && t.TimerStoppedAt == null, ct);

        if (hasRunning)
        {
            return DomainError.Conflict(
                "timer.already_running",
                "You already have a running timer. Stop it before starting a new one.").ToHttpResult();
        }

        var now = clock.UtcNow;
        var entry = new TimeEntry
        {
            Id = Guid.NewGuid(),
            FirmId = firmId,
            MatterId = request.MatterId,
            UserId = currentUserId,
            EntryDate = DateOnly.FromDateTime(now.UtcDateTime),
            Description = request.Description?.Trim() ?? string.Empty,
            RawHours = 0m,
            RoundedHours = 0m,
            HourlyRate = 0m,
            Amount = 0m,
            IsBillable = request.IsBillable,
            TimerStartedAt = now,
            TimerStoppedAt = null,
            CreatedAt = now,
            UpdatedAt = now,
        };

        db.TimeEntries.Add(entry);
        await db.SaveChangesAsync(ct);

        await audit.WriteAsync(
            new AuditEvent("timer.started", nameof(TimeEntry), entry.Id, new { entry.MatterId }),
            ct);

        var loaded = await LoadDtoAsync(db, entry.Id, ct);
        return Results.Created($"/api/time-entries/{entry.Id}", loaded);
    }

    private static async Task<IResult> StopTimerAsync(
        StopTimerRequest? request,
        IValidator<StopTimerRequest> validator,
        AppDbContext db,
        ITenantContext tenantContext,
        IClock clock,
        IAuditWriter audit,
        CancellationToken ct)
    {
        if (request is not null)
        {
            var validation = await validator.ValidateAsync(request, ct);
            if (!validation.IsValid)
            {
                return DomainError.Validation(
                    "Invalid stop timer payload.",
                    new Dictionary<string, string[]>(validation.ToDictionary())).ToHttpResult();
            }
        }

        var firmId = tenantContext.RequireFirmId();
        var currentUserId = tenantContext.RequireUserId();

        var entry = await db.TimeEntries.FirstOrDefaultAsync(
            t => t.UserId == currentUserId && t.TimerStartedAt != null && t.TimerStoppedAt == null,
            ct);

        if (entry is null)
        {
            return DomainError.NotFound("timer.not_running", "No running timer found.").ToHttpResult();
        }

        if (request?.MatterId is Guid newMatterId && newMatterId != entry.MatterId)
        {
            var matterExists = await db.Matters.AsNoTracking().AnyAsync(m => m.Id == newMatterId, ct);
            if (!matterExists)
            {
                return DomainError.NotFound("matter.not_found", "Matter not found.").ToHttpResult();
            }

            entry.MatterId = newMatterId;
        }

        if (request?.Description is not null)
        {
            entry.Description = request.Description.Trim();
        }

        if (request?.IsBillable is bool isBillable)
        {
            entry.IsBillable = isBillable;
        }

        var now = clock.UtcNow;
        var elapsed = now - entry.TimerStartedAt!.Value;
        if (elapsed <= TimeSpan.Zero)
        {
            elapsed = TimeSpan.FromSeconds(1);
        }

        var firm = await db.Firms.AsNoTracking().FirstAsync(f => f.Id == firmId, ct);
        var roundedHours = TimeRounding.RoundUpDuration(elapsed, firm.TimeIncrementHours);
        var rawHours = Math.Round((decimal)elapsed.TotalSeconds / 3600m, 2, MidpointRounding.AwayFromZero);

        var hourlyRate = 0m;
        var amount = 0m;
        if (entry.IsBillable)
        {
            var rateResult = await ResolveRateAsync(db, entry.MatterId, entry.UserId, entry.EntryDate, ct);
            if (!rateResult.IsSuccess)
            {
                return rateResult.Error!.ToHttpResult();
            }

            hourlyRate = rateResult.Value!.HourlyRate;
            amount = TimeRounding.CalculateBillableAmount(roundedHours, hourlyRate);
        }

        entry.RawHours = rawHours;
        entry.RoundedHours = roundedHours;
        entry.HourlyRate = hourlyRate;
        entry.Amount = amount;
        entry.TimerStoppedAt = now;
        entry.UpdatedAt = now;

        await db.SaveChangesAsync(ct);

        await audit.WriteAsync(
            new AuditEvent(
                "timer.stopped",
                nameof(TimeEntry),
                entry.Id,
                new { entry.MatterId, entry.RoundedHours, entry.HourlyRate, entry.Amount }),
            ct);

        var loaded = await LoadDtoAsync(db, entry.Id, ct);
        return Results.Ok(loaded);
    }

    private static async Task<Result<ResolvedRate>> ResolveRateAsync(
        AppDbContext db,
        Guid matterId,
        Guid userId,
        DateOnly asOfDate,
        CancellationToken ct)
    {
        var candidates = await db.RateCards
            .AsNoTracking()
            .Where(r =>
                (r.MatterId == null || r.MatterId == matterId) &&
                (r.UserId == null || r.UserId == userId))
            .Select(r => new RateCandidate(
                r.Id,
                r.HourlyRate,
                r.MatterId,
                r.UserId,
                r.EffectiveFrom,
                r.EffectiveTo))
            .ToListAsync(ct);

        return RateResolver.Resolve(candidates, matterId, userId, asOfDate);
    }

    private static bool HasBillingAccess(string? role) =>
        string.Equals(role, AuthPolicies.FirmAdmin, StringComparison.Ordinal) ||
        string.Equals(role, AuthPolicies.Billing, StringComparison.Ordinal);

    private static async Task<TimeEntryDto> LoadDtoAsync(AppDbContext db, Guid id, CancellationToken ct)
    {
        var loaded = await db.TimeEntries
            .AsNoTracking()
            .Include(t => t.Matter)
            .Include(t => t.User)
            .FirstAsync(t => t.Id == id, ct);

        return ToDto(loaded);
    }

    private static TimeEntryDto ToDto(TimeEntry t) => new(
        t.Id,
        t.MatterId,
        t.Matter?.Code,
        t.Matter?.Title,
        t.UserId,
        t.User?.FullName,
        t.EntryDate,
        t.Description,
        t.RawHours,
        t.RoundedHours,
        t.HourlyRate,
        t.Amount,
        t.IsBillable,
        t.IsRunning,
        t.TimerStartedAt,
        t.TimerStoppedAt,
        t.InvoiceLineId,
        t.CreatedAt,
        t.UpdatedAt);
}
