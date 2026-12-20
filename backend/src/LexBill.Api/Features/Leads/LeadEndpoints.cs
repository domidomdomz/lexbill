using FluentValidation;
using LexBill.Api.Common.Auth;
using LexBill.Api.Common.Errors;
using LexBill.Api.Common.Tenancy;
using LexBill.Api.Common.Time;
using LexBill.Api.Persistence;
using LexBill.Api.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace LexBill.Api.Features.Leads;

public static class LeadEndpoints
{
    public static IEndpointRouteBuilder MapLeadEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/leads").WithTags("Leads");

        group.MapGet("/", ListLeadsAsync)
            .WithName("ListLeads")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapGet("/{id:guid}", GetLeadAsync)
            .WithName("GetLead")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapPost("/", CreateLeadAsync)
            .WithName("CreateLead")
            .RequireAuthorization(AuthPolicies.LegalOps);

        group.MapPut("/{id:guid}", UpdateLeadAsync)
            .WithName("UpdateLead")
            .RequireAuthorization(AuthPolicies.LegalOps);

        group.MapPatch("/{id:guid}/stage", MoveLeadStageAsync)
            .WithName("MoveLeadStage")
            .RequireAuthorization(AuthPolicies.LegalOps);

        group.MapDelete("/{id:guid}", DeleteLeadAsync)
            .WithName("DeleteLead")
            .RequireAuthorization(AuthPolicies.LegalOps);

        group.MapGet("/{id:guid}/notes", ListActivityNotesAsync)
            .WithName("ListLeadNotes")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapPost("/{id:guid}/notes", CreateActivityNoteAsync)
            .WithName("CreateLeadNote")
            .RequireAuthorization(AuthPolicies.LegalOps);

        group.MapDelete("/{id:guid}/notes/{noteId:guid}", DeleteActivityNoteAsync)
            .WithName("DeleteLeadNote")
            .RequireAuthorization(AuthPolicies.LegalOps);

        return app;
    }

    private static async Task<IResult> ListLeadsAsync(
        AppDbContext db,
        string? q,
        Guid? stageId,
        Guid? assignedAttorneyId,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        var normalizedPage = Math.Max(1, page);
        var normalizedPageSize = Math.Clamp(pageSize, 1, 100);

        IQueryable<Lead> query = db.Leads.AsNoTracking();

        if (stageId.HasValue)
        {
            query = query.Where(l => l.LeadStageId == stageId.Value);
        }

        if (assignedAttorneyId.HasValue)
        {
            query = query.Where(l => l.AssignedAttorneyId == assignedAttorneyId.Value);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var pattern = $"%{q.Trim()}%";
            query = query.Where(l =>
                EF.Functions.ILike(l.Title, pattern) ||
                (l.Source != null && EF.Functions.ILike(l.Source, pattern)) ||
                (l.Description != null && EF.Functions.ILike(l.Description, pattern)));
        }

        var totalCount = await query.CountAsync(ct);
        var totalPages = totalCount == 0
            ? 0
            : (int)Math.Ceiling(totalCount / (double)normalizedPageSize);

        var items = await query
            .OrderByDescending(l => l.UpdatedAt)
            .ThenBy(l => l.Id)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .Select(l => new LeadDto(
                l.Id,
                l.Title,
                l.LeadStageId,
                l.LeadStage!.Name,
                l.LeadStage.IsWon,
                l.LeadStage.IsLost,
                l.ContactId,
                l.Contact != null ? l.Contact.DisplayName : null,
                l.AssignedAttorneyId,
                l.AssignedAttorney != null ? l.AssignedAttorney.FullName : null,
                l.EstimatedValue,
                l.Source,
                l.Description,
                l.ActivityNotes.Count,
                l.CreatedAt,
                l.UpdatedAt))
            .ToListAsync(ct);

        return Results.Ok(new PagedLeadsResponse(
            Items: items,
            Page: normalizedPage,
            PageSize: normalizedPageSize,
            TotalCount: totalCount,
            TotalPages: totalPages));
    }

    private static async Task<IResult> GetLeadAsync(
        Guid id,
        AppDbContext db,
        CancellationToken ct)
    {
        var dto = await LoadLeadDetailDtoAsync(db, id, ct);
        if (dto is null)
        {
            return DomainError.NotFound("lead.not_found", "Lead not found.").ToHttpResult();
        }

        return Results.Ok(dto);
    }

    private static async Task<IResult> CreateLeadAsync(
        UpsertLeadRequest request,
        IValidator<UpsertLeadRequest> validator,
        AppDbContext db,
        ITenantContext tenantContext,
        IClock clock,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return DomainError.Validation(
                "One or more validation errors occurred.",
                new Dictionary<string, string[]>(validation.ToDictionary())).ToHttpResult();
        }

        var referenceError = await ValidateReferencesAsync(
            db,
            tenantContext.RequireFirmId(),
            request.LeadStageId,
            request.ContactId,
            request.AssignedAttorneyId,
            ct);
        if (referenceError is not null)
        {
            return referenceError.ToHttpResult();
        }

        var now = clock.UtcNow;
        var entity = new Lead
        {
            Id = Guid.NewGuid(),
            Title = request.Title.Trim(),
            LeadStageId = request.LeadStageId,
            ContactId = request.ContactId,
            AssignedAttorneyId = request.AssignedAttorneyId,
            EstimatedValue = request.EstimatedValue,
            Source = NormalizeOptional(request.Source),
            Description = NormalizeOptional(request.Description),
            CreatedAt = now,
            UpdatedAt = now,
        };

        db.Leads.Add(entity);
        await db.SaveChangesAsync(ct);

        var dto = await LoadLeadDetailDtoAsync(db, entity.Id, ct);
        return Results.Created($"/api/leads/{entity.Id}", dto);
    }

    private static async Task<IResult> UpdateLeadAsync(
        Guid id,
        UpsertLeadRequest request,
        IValidator<UpsertLeadRequest> validator,
        AppDbContext db,
        ITenantContext tenantContext,
        IClock clock,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return DomainError.Validation(
                "One or more validation errors occurred.",
                new Dictionary<string, string[]>(validation.ToDictionary())).ToHttpResult();
        }

        var entity = await db.Leads.SingleOrDefaultAsync(l => l.Id == id, ct);
        if (entity is null)
        {
            return DomainError.NotFound("lead.not_found", "Lead not found.").ToHttpResult();
        }

        var referenceError = await ValidateReferencesAsync(
            db,
            tenantContext.RequireFirmId(),
            request.LeadStageId,
            request.ContactId,
            request.AssignedAttorneyId,
            ct);
        if (referenceError is not null)
        {
            return referenceError.ToHttpResult();
        }

        entity.Title = request.Title.Trim();
        entity.LeadStageId = request.LeadStageId;
        entity.ContactId = request.ContactId;
        entity.AssignedAttorneyId = request.AssignedAttorneyId;
        entity.EstimatedValue = request.EstimatedValue;
        entity.Source = NormalizeOptional(request.Source);
        entity.Description = NormalizeOptional(request.Description);
        entity.UpdatedAt = clock.UtcNow;

        await db.SaveChangesAsync(ct);

        var dto = await LoadLeadDetailDtoAsync(db, entity.Id, ct);
        return Results.Ok(dto);
    }

    private static async Task<IResult> MoveLeadStageAsync(
        Guid id,
        MoveLeadStageRequest request,
        IValidator<MoveLeadStageRequest> validator,
        AppDbContext db,
        IClock clock,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return DomainError.Validation(
                "One or more validation errors occurred.",
                new Dictionary<string, string[]>(validation.ToDictionary())).ToHttpResult();
        }

        var entity = await db.Leads.SingleOrDefaultAsync(l => l.Id == id, ct);
        if (entity is null)
        {
            return DomainError.NotFound("lead.not_found", "Lead not found.").ToHttpResult();
        }

        var stageExists = await db.LeadStages.AnyAsync(s => s.Id == request.LeadStageId, ct);
        if (!stageExists)
        {
            return DomainError.NotFound("lead_stage.not_found", "Lead stage not found.").ToHttpResult();
        }

        entity.LeadStageId = request.LeadStageId;
        entity.UpdatedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);

        var dto = await LoadLeadDetailDtoAsync(db, entity.Id, ct);
        return Results.Ok(dto);
    }

    private static async Task<IResult> DeleteLeadAsync(
        Guid id,
        AppDbContext db,
        CancellationToken ct)
    {
        var entity = await db.Leads.SingleOrDefaultAsync(l => l.Id == id, ct);
        if (entity is null)
        {
            return DomainError.NotFound("lead.not_found", "Lead not found.").ToHttpResult();
        }

        db.Leads.Remove(entity);
        await db.SaveChangesAsync(ct);

        return Results.NoContent();
    }

    private static async Task<IResult> ListActivityNotesAsync(
        Guid id,
        AppDbContext db,
        CancellationToken ct)
    {
        var leadExists = await db.Leads.AnyAsync(l => l.Id == id, ct);
        if (!leadExists)
        {
            return DomainError.NotFound("lead.not_found", "Lead not found.").ToHttpResult();
        }

        var notes = await db.ActivityNotes
            .AsNoTracking()
            .Where(n => n.LeadId == id)
            .OrderByDescending(n => n.CreatedAt)
            .ThenBy(n => n.Id)
            .Select(n => new ActivityNoteDto(
                n.Id,
                n.LeadId,
                n.AuthorUserId,
                n.AuthorUser!.FullName,
                n.Body,
                n.CreatedAt))
            .ToListAsync(ct);

        return Results.Ok(notes);
    }

    private static async Task<IResult> CreateActivityNoteAsync(
        Guid id,
        CreateActivityNoteRequest request,
        IValidator<CreateActivityNoteRequest> validator,
        AppDbContext db,
        ITenantContext tenantContext,
        IClock clock,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return DomainError.Validation(
                "One or more validation errors occurred.",
                new Dictionary<string, string[]>(validation.ToDictionary())).ToHttpResult();
        }

        var lead = await db.Leads.SingleOrDefaultAsync(l => l.Id == id, ct);
        if (lead is null)
        {
            return DomainError.NotFound("lead.not_found", "Lead not found.").ToHttpResult();
        }

        var userId = tenantContext.RequireUserId();
        var now = clock.UtcNow;
        var note = new ActivityNote
        {
            Id = Guid.NewGuid(),
            LeadId = lead.Id,
            AuthorUserId = userId,
            Body = request.Body.Trim(),
            CreatedAt = now,
        };

        lead.UpdatedAt = now;
        db.ActivityNotes.Add(note);
        await db.SaveChangesAsync(ct);

        var authorName = await db.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.FullName)
            .SingleAsync(ct);

        var dto = new ActivityNoteDto(
            Id: note.Id,
            LeadId: note.LeadId,
            AuthorUserId: note.AuthorUserId,
            AuthorName: authorName,
            Body: note.Body,
            CreatedAt: note.CreatedAt);

        return Results.Created($"/api/leads/{lead.Id}/notes/{note.Id}", dto);
    }

    private static async Task<IResult> DeleteActivityNoteAsync(
        Guid id,
        Guid noteId,
        AppDbContext db,
        CancellationToken ct)
    {
        var note = await db.ActivityNotes
            .SingleOrDefaultAsync(n => n.LeadId == id && n.Id == noteId, ct);
        if (note is null)
        {
            return DomainError.NotFound("activity_note.not_found", "Activity note not found.").ToHttpResult();
        }

        db.ActivityNotes.Remove(note);
        await db.SaveChangesAsync(ct);

        return Results.NoContent();
    }

    private static async Task<DomainError?> ValidateReferencesAsync(
        AppDbContext db,
        Guid firmId,
        Guid leadStageId,
        Guid? contactId,
        Guid? assignedAttorneyId,
        CancellationToken ct)
    {
        var stageExists = await db.LeadStages.AnyAsync(s => s.Id == leadStageId, ct);
        if (!stageExists)
        {
            return DomainError.NotFound("lead_stage.not_found", "Lead stage not found.");
        }

        if (contactId.HasValue)
        {
            var contactExists = await db.Contacts.AnyAsync(c => c.Id == contactId.Value, ct);
            if (!contactExists)
            {
                return DomainError.NotFound("contact.not_found", "Contact not found.");
            }
        }

        if (assignedAttorneyId.HasValue)
        {
            var userExists = await db.Users.AnyAsync(
                u => u.Id == assignedAttorneyId.Value && u.FirmId == firmId,
                ct);
            if (!userExists)
            {
                return DomainError.NotFound("user.not_found", "Assigned attorney not found.");
            }
        }

        return null;
    }

    private static async Task<LeadDetailDto?> LoadLeadDetailDtoAsync(
        AppDbContext db,
        Guid id,
        CancellationToken ct)
    {
        var lead = await db.Leads
            .AsNoTracking()
            .Where(l => l.Id == id)
            .Select(l => new
            {
                l.Id,
                l.Title,
                l.LeadStageId,
                LeadStageName = l.LeadStage!.Name,
                IsWonStage = l.LeadStage.IsWon,
                IsLostStage = l.LeadStage.IsLost,
                l.ContactId,
                ContactName = l.Contact != null ? l.Contact.DisplayName : null,
                l.AssignedAttorneyId,
                AssignedAttorneyName = l.AssignedAttorney != null ? l.AssignedAttorney.FullName : null,
                l.EstimatedValue,
                l.Source,
                l.Description,
                l.CreatedAt,
                l.UpdatedAt,
            })
            .SingleOrDefaultAsync(ct);

        if (lead is null)
        {
            return null;
        }

        var notes = await db.ActivityNotes
            .AsNoTracking()
            .Where(n => n.LeadId == id)
            .OrderByDescending(n => n.CreatedAt)
            .ThenBy(n => n.Id)
            .Select(n => new ActivityNoteDto(
                n.Id,
                n.LeadId,
                n.AuthorUserId,
                n.AuthorUser!.FullName,
                n.Body,
                n.CreatedAt))
            .ToListAsync(ct);

        return new LeadDetailDto(
            Id: lead.Id,
            Title: lead.Title,
            LeadStageId: lead.LeadStageId,
            LeadStageName: lead.LeadStageName,
            IsWonStage: lead.IsWonStage,
            IsLostStage: lead.IsLostStage,
            ContactId: lead.ContactId,
            ContactName: lead.ContactName,
            AssignedAttorneyId: lead.AssignedAttorneyId,
            AssignedAttorneyName: lead.AssignedAttorneyName,
            EstimatedValue: lead.EstimatedValue,
            Source: lead.Source,
            Description: lead.Description,
            Notes: notes,
            CreatedAt: lead.CreatedAt,
            UpdatedAt: lead.UpdatedAt);
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
