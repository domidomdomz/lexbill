using System.Globalization;
using FluentValidation;
using LexBill.Api.Common.Audit;
using LexBill.Api.Common.Auth;
using LexBill.Api.Common.Errors;
using LexBill.Api.Common.Tenancy;
using LexBill.Api.Common.Time;
using LexBill.Api.Persistence;
using LexBill.Api.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace LexBill.Api.Features.Matters;

public static class MatterEndpoints
{
    public static IEndpointRouteBuilder MapMatterEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/matters").WithTags("Matters");

        group.MapGet("/", ListMattersAsync)
            .WithName("ListMatters")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapGet("/{id:guid}", GetMatterAsync)
            .WithName("GetMatter")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapPost("/", CreateMatterAsync)
            .WithName("CreateMatter")
            .RequireAuthorization(AuthPolicies.LegalOps);

        group.MapPut("/{id:guid}", UpdateMatterAsync)
            .WithName("UpdateMatter")
            .RequireAuthorization(AuthPolicies.LegalOps);

        group.MapDelete("/{id:guid}", DeleteMatterAsync)
            .WithName("DeleteMatter")
            .RequireAuthorization(AuthPolicies.LegalOps);

        group.MapGet("/{id:guid}/parties", ListMatterPartiesAsync)
            .WithName("ListMatterParties")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapPost("/{id:guid}/parties", CreateMatterPartyAsync)
            .WithName("CreateMatterParty")
            .RequireAuthorization(AuthPolicies.LegalOps);

        group.MapPut("/{id:guid}/parties/{partyId:guid}", UpdateMatterPartyAsync)
            .WithName("UpdateMatterParty")
            .RequireAuthorization(AuthPolicies.LegalOps);

        group.MapDelete("/{id:guid}/parties/{partyId:guid}", DeleteMatterPartyAsync)
            .WithName("DeleteMatterParty")
            .RequireAuthorization(AuthPolicies.LegalOps);

        app.MapPost("/api/leads/{id:guid}/convert", ConvertLeadToMatterAsync)
            .WithName("ConvertLeadToMatter")
            .WithTags("Leads", "Matters")
            .RequireAuthorization(AuthPolicies.LegalOps);

        return app;
    }

    private static async Task<IResult> ListMattersAsync(
        AppDbContext db,
        string? q,
        string? status,
        Guid? clientContactId,
        Guid? responsibleAttorneyId,
        Guid? practiceAreaId,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        var normalizedPage = Math.Max(1, page);
        var normalizedPageSize = Math.Clamp(pageSize, 1, 100);

        IQueryable<Matter> query = db.Matters.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<MatterStatus>(status.Trim(), ignoreCase: true, out var parsedStatus))
            {
                return DomainError.Validation(
                    "Invalid status filter.",
                    new Dictionary<string, string[]> { ["status"] = ["Status must be Open, OnHold, or Closed."] })
                    .ToHttpResult();
            }

            query = query.Where(m => m.Status == parsedStatus);
        }

        if (clientContactId.HasValue)
        {
            query = query.Where(m => m.ClientContactId == clientContactId.Value);
        }

        if (responsibleAttorneyId.HasValue)
        {
            query = query.Where(m => m.ResponsibleAttorneyId == responsibleAttorneyId.Value);
        }

        if (practiceAreaId.HasValue)
        {
            query = query.Where(m => m.PracticeAreaId == practiceAreaId.Value);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var pattern = $"%{q.Trim()}%";
            query = query.Where(m =>
                EF.Functions.ILike(m.Code, pattern) ||
                EF.Functions.ILike(m.Title, pattern) ||
                (m.Description != null && EF.Functions.ILike(m.Description, pattern)) ||
                EF.Functions.ILike(m.ClientContact!.DisplayName, pattern));
        }

        var totalCount = await query.CountAsync(ct);
        var totalPages = totalCount == 0
            ? 0
            : (int)Math.Ceiling(totalCount / (double)normalizedPageSize);

        var items = await query
            .OrderByDescending(m => m.CreatedAt)
            .ThenBy(m => m.Id)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .Select(m => new MatterDto(
                m.Id,
                m.Code,
                m.Title,
                m.Description,
                m.ClientContactId,
                m.ClientContact!.DisplayName,
                m.ResponsibleAttorneyId,
                m.ResponsibleAttorney != null ? m.ResponsibleAttorney.FullName : null,
                m.PracticeAreaId,
                m.PracticeArea != null ? m.PracticeArea.Name : null,
                m.Status.ToString(),
                m.BillingArrangement.ToString(),
                m.FlatFeeAmount,
                m.RetainerTarget,
                m.OpenedDate,
                m.ClosedDate,
                m.Parties.Count,
                m.CreatedAt,
                m.UpdatedAt))
            .ToListAsync(ct);

        return Results.Ok(new PagedMattersResponse(
            Items: items,
            Page: normalizedPage,
            PageSize: normalizedPageSize,
            TotalCount: totalCount,
            TotalPages: totalPages));
    }

    private static async Task<IResult> GetMatterAsync(
        Guid id,
        AppDbContext db,
        CancellationToken ct)
    {
        var dto = await LoadMatterDetailDtoAsync(db, id, ct);
        if (dto is null)
        {
            return DomainError.NotFound("matter.not_found", "Matter not found.").ToHttpResult();
        }

        return Results.Ok(dto);
    }

    private static async Task<IResult> CreateMatterAsync(
        UpsertMatterRequest request,
        IValidator<UpsertMatterRequest> validator,
        AppDbContext db,
        ITenantContext tenantContext,
        IClock clock,
        IAuditWriter auditWriter,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return DomainError.Validation(
                "One or more validation errors occurred.",
                new Dictionary<string, string[]>(validation.ToDictionary())).ToHttpResult();
        }

        var firmId = tenantContext.RequireFirmId();
        var referenceError = await ValidateReferencesAsync(
            db,
            firmId,
            request.ClientContactId,
            request.ResponsibleAttorneyId,
            request.PracticeAreaId,
            ct);
        if (referenceError is not null)
        {
            return referenceError.ToHttpResult();
        }

        var status = string.IsNullOrWhiteSpace(request.Status)
            ? MatterStatus.Open
            : Enum.Parse<MatterStatus>(request.Status.Trim(), ignoreCase: true);
        var billingArrangement = Enum.Parse<BillingArrangement>(request.BillingArrangement.Trim(), ignoreCase: true);
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var code = await GenerateNextMatterCodeAsync(db, firmId, ct);

        var entity = new Matter
        {
            Id = Guid.NewGuid(),
            Code = code,
            Title = request.Title.Trim(),
            Description = NormalizeOptional(request.Description),
            ClientContactId = request.ClientContactId,
            ResponsibleAttorneyId = request.ResponsibleAttorneyId,
            PracticeAreaId = request.PracticeAreaId,
            Status = status,
            BillingArrangement = billingArrangement,
            FlatFeeAmount = request.FlatFeeAmount,
            RetainerTarget = request.RetainerTarget,
            OpenedDate = request.OpenedDate ?? today,
            ClosedDate = status == MatterStatus.Closed ? (request.ClosedDate ?? today) : request.ClosedDate,
            CreatedAt = now,
            UpdatedAt = now,
        };

        db.Matters.Add(entity);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        await auditWriter.WriteAsync(
            new AuditEvent("matter.created", nameof(Matter), entity.Id, new { entity.Code, entity.Title }),
            ct);

        var dto = await LoadMatterDetailDtoAsync(db, entity.Id, ct);
        return Results.Created($"/api/matters/{entity.Id}", dto);
    }

    private static async Task<IResult> UpdateMatterAsync(
        Guid id,
        UpsertMatterRequest request,
        IValidator<UpsertMatterRequest> validator,
        AppDbContext db,
        ITenantContext tenantContext,
        IClock clock,
        IAuditWriter auditWriter,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return DomainError.Validation(
                "One or more validation errors occurred.",
                new Dictionary<string, string[]>(validation.ToDictionary())).ToHttpResult();
        }

        var entity = await db.Matters.SingleOrDefaultAsync(m => m.Id == id, ct);
        if (entity is null)
        {
            return DomainError.NotFound("matter.not_found", "Matter not found.").ToHttpResult();
        }

        var referenceError = await ValidateReferencesAsync(
            db,
            tenantContext.RequireFirmId(),
            request.ClientContactId,
            request.ResponsibleAttorneyId,
            request.PracticeAreaId,
            ct);
        if (referenceError is not null)
        {
            return referenceError.ToHttpResult();
        }

        var status = string.IsNullOrWhiteSpace(request.Status)
            ? entity.Status
            : Enum.Parse<MatterStatus>(request.Status.Trim(), ignoreCase: true);
        var billingArrangement = Enum.Parse<BillingArrangement>(request.BillingArrangement.Trim(), ignoreCase: true);
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        entity.Title = request.Title.Trim();
        entity.Description = NormalizeOptional(request.Description);
        entity.ClientContactId = request.ClientContactId;
        entity.ResponsibleAttorneyId = request.ResponsibleAttorneyId;
        entity.PracticeAreaId = request.PracticeAreaId;
        entity.Status = status;
        entity.BillingArrangement = billingArrangement;
        entity.FlatFeeAmount = request.FlatFeeAmount;
        entity.RetainerTarget = request.RetainerTarget;
        if (request.OpenedDate.HasValue)
        {
            entity.OpenedDate = request.OpenedDate.Value;
        }
        entity.ClosedDate = status == MatterStatus.Closed
            ? (request.ClosedDate ?? entity.ClosedDate ?? today)
            : request.ClosedDate;
        entity.UpdatedAt = now;

        await db.SaveChangesAsync(ct);

        await auditWriter.WriteAsync(
            new AuditEvent(
                "matter.updated",
                nameof(Matter),
                entity.Id,
                new
                {
                    entity.Code,
                    entity.Title,
                    Status = entity.Status.ToString(),
                    BillingArrangement = entity.BillingArrangement.ToString(),
                }),
            ct);

        var dto = await LoadMatterDetailDtoAsync(db, entity.Id, ct);
        return Results.Ok(dto);
    }

    private static async Task<IResult> DeleteMatterAsync(
        Guid id,
        AppDbContext db,
        IAuditWriter auditWriter,
        CancellationToken ct)
    {
        var entity = await db.Matters.SingleOrDefaultAsync(m => m.Id == id, ct);
        if (entity is null)
        {
            return DomainError.NotFound("matter.not_found", "Matter not found.").ToHttpResult();
        }

        var code = entity.Code;
        var title = entity.Title;

        db.Matters.Remove(entity);
        await db.SaveChangesAsync(ct);

        await auditWriter.WriteAsync(
            new AuditEvent("matter.deleted", nameof(Matter), id, new { Code = code, Title = title }),
            ct);

        return Results.NoContent();
    }

    private static async Task<IResult> ListMatterPartiesAsync(
        Guid id,
        AppDbContext db,
        CancellationToken ct)
    {
        var matterExists = await db.Matters.AnyAsync(m => m.Id == id, ct);
        if (!matterExists)
        {
            return DomainError.NotFound("matter.not_found", "Matter not found.").ToHttpResult();
        }

        var parties = await db.MatterParties
            .AsNoTracking()
            .Where(p => p.MatterId == id)
            .OrderBy(p => p.Role)
            .ThenBy(p => p.Name)
            .Select(p => new MatterPartyDto(
                p.Id,
                p.MatterId,
                p.ContactId,
                p.Contact != null ? p.Contact.DisplayName : null,
                p.Name,
                p.Role.ToString(),
                p.Notes,
                p.CreatedAt))
            .ToListAsync(ct);

        return Results.Ok(parties);
    }

    private static async Task<IResult> CreateMatterPartyAsync(
        Guid id,
        UpsertMatterPartyRequest request,
        IValidator<UpsertMatterPartyRequest> validator,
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

        var matter = await db.Matters.SingleOrDefaultAsync(m => m.Id == id, ct);
        if (matter is null)
        {
            return DomainError.NotFound("matter.not_found", "Matter not found.").ToHttpResult();
        }

        string? contactName = null;
        if (request.ContactId.HasValue)
        {
            contactName = await db.Contacts
                .AsNoTracking()
                .Where(c => c.Id == request.ContactId.Value)
                .Select(c => c.DisplayName)
                .SingleOrDefaultAsync(ct);
            if (contactName is null)
            {
                return DomainError.NotFound("contact.not_found", "Contact not found.").ToHttpResult();
            }
        }

        var now = clock.UtcNow;
        var party = new MatterParty
        {
            Id = Guid.NewGuid(),
            MatterId = matter.Id,
            ContactId = request.ContactId,
            Name = request.Name.Trim(),
            Role = Enum.Parse<MatterPartyRole>(request.Role.Trim(), ignoreCase: true),
            Notes = NormalizeOptional(request.Notes),
            CreatedAt = now,
        };

        matter.UpdatedAt = now;
        db.MatterParties.Add(party);
        await db.SaveChangesAsync(ct);

        var dto = new MatterPartyDto(
            Id: party.Id,
            MatterId: party.MatterId,
            ContactId: party.ContactId,
            ContactName: contactName,
            Name: party.Name,
            Role: party.Role.ToString(),
            Notes: party.Notes,
            CreatedAt: party.CreatedAt);

        return Results.Created($"/api/matters/{matter.Id}/parties/{party.Id}", dto);
    }

    private static async Task<IResult> UpdateMatterPartyAsync(
        Guid id,
        Guid partyId,
        UpsertMatterPartyRequest request,
        IValidator<UpsertMatterPartyRequest> validator,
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

        var party = await db.MatterParties
            .SingleOrDefaultAsync(p => p.MatterId == id && p.Id == partyId, ct);
        if (party is null)
        {
            return DomainError.NotFound("matter_party.not_found", "Matter party not found.").ToHttpResult();
        }

        string? contactName = null;
        if (request.ContactId.HasValue)
        {
            contactName = await db.Contacts
                .AsNoTracking()
                .Where(c => c.Id == request.ContactId.Value)
                .Select(c => c.DisplayName)
                .SingleOrDefaultAsync(ct);
            if (contactName is null)
            {
                return DomainError.NotFound("contact.not_found", "Contact not found.").ToHttpResult();
            }
        }

        party.ContactId = request.ContactId;
        party.Name = request.Name.Trim();
        party.Role = Enum.Parse<MatterPartyRole>(request.Role.Trim(), ignoreCase: true);
        party.Notes = NormalizeOptional(request.Notes);

        var matter = await db.Matters.SingleOrDefaultAsync(m => m.Id == id, ct);
        if (matter is not null)
        {
            matter.UpdatedAt = clock.UtcNow;
        }

        await db.SaveChangesAsync(ct);

        var dto = new MatterPartyDto(
            Id: party.Id,
            MatterId: party.MatterId,
            ContactId: party.ContactId,
            ContactName: contactName,
            Name: party.Name,
            Role: party.Role.ToString(),
            Notes: party.Notes,
            CreatedAt: party.CreatedAt);

        return Results.Ok(dto);
    }

    private static async Task<IResult> DeleteMatterPartyAsync(
        Guid id,
        Guid partyId,
        AppDbContext db,
        CancellationToken ct)
    {
        var party = await db.MatterParties
            .SingleOrDefaultAsync(p => p.MatterId == id && p.Id == partyId, ct);
        if (party is null)
        {
            return DomainError.NotFound("matter_party.not_found", "Matter party not found.").ToHttpResult();
        }

        db.MatterParties.Remove(party);
        await db.SaveChangesAsync(ct);

        return Results.NoContent();
    }

    private static async Task<IResult> ConvertLeadToMatterAsync(
        Guid id,
        ConvertLeadToMatterRequest request,
        IValidator<ConvertLeadToMatterRequest> validator,
        AppDbContext db,
        ITenantContext tenantContext,
        IClock clock,
        IAuditWriter auditWriter,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return DomainError.Validation(
                "One or more validation errors occurred.",
                new Dictionary<string, string[]>(validation.ToDictionary())).ToHttpResult();
        }

        var firmId = tenantContext.RequireFirmId();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var lead = await db.Leads.SingleOrDefaultAsync(l => l.Id == id, ct);
        if (lead is null)
        {
            return DomainError.NotFound("lead.not_found", "Lead not found.").ToHttpResult();
        }

        var clientContactId = request.ClientContactId ?? lead.ContactId;
        if (!clientContactId.HasValue || clientContactId.Value == Guid.Empty)
        {
            return DomainError.Validation(
                "A client contact is required to convert a lead into a matter.",
                new Dictionary<string, string[]>
                {
                    [nameof(ConvertLeadToMatterRequest.ClientContactId)] = ["ClientContactId is required when the lead has no linked contact."],
                }).ToHttpResult();
        }

        var responsibleAttorneyId = request.ResponsibleAttorneyId ?? lead.AssignedAttorneyId;
        var referenceError = await ValidateReferencesAsync(
            db,
            firmId,
            clientContactId.Value,
            responsibleAttorneyId,
            request.PracticeAreaId,
            ct);
        if (referenceError is not null)
        {
            return referenceError.ToHttpResult();
        }

        var code = await GenerateNextMatterCodeAsync(db, firmId, ct);
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var billingArrangement = string.IsNullOrWhiteSpace(request.BillingArrangement)
            ? BillingArrangement.Hourly
            : Enum.Parse<BillingArrangement>(request.BillingArrangement.Trim(), ignoreCase: true);

        var matter = new Matter
        {
            Id = Guid.NewGuid(),
            Code = code,
            Title = string.IsNullOrWhiteSpace(request.Title) ? lead.Title : request.Title.Trim(),
            Description = request.Description is not null ? NormalizeOptional(request.Description) : lead.Description,
            ClientContactId = clientContactId.Value,
            ResponsibleAttorneyId = responsibleAttorneyId,
            PracticeAreaId = request.PracticeAreaId,
            Status = MatterStatus.Open,
            BillingArrangement = billingArrangement,
            FlatFeeAmount = request.FlatFeeAmount,
            RetainerTarget = request.RetainerTarget,
            OpenedDate = request.OpenedDate ?? today,
            CreatedAt = now,
            UpdatedAt = now,
        };

        var wonStageId = await db.LeadStages
            .AsNoTracking()
            .Where(s => s.IsWon)
            .OrderBy(s => s.SortOrder)
            .Select(s => (Guid?)s.Id)
            .FirstOrDefaultAsync(ct);

        if (wonStageId.HasValue)
        {
            lead.LeadStageId = wonStageId.Value;
        }

        if (!lead.ContactId.HasValue)
        {
            lead.ContactId = clientContactId.Value;
        }

        lead.UpdatedAt = now;

        db.Matters.Add(matter);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        await auditWriter.WriteAsync(
            new AuditEvent(
                "matter.converted_from_lead",
                nameof(Matter),
                matter.Id,
                new { LeadId = lead.Id, matter.Code, matter.Title }),
            ct);

        var dto = await LoadMatterDetailDtoAsync(db, matter.Id, ct);
        return Results.Created($"/api/matters/{matter.Id}", dto);
    }

    private static async Task<string> GenerateNextMatterCodeAsync(
        AppDbContext db,
        Guid firmId,
        CancellationToken ct)
    {
        // Lock the firm row inside the active transaction to serialize per-firm sequential MAT-xxxx numbering.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT \"Id\" FROM firms WHERE \"Id\" = {firmId} FOR UPDATE",
            ct);

        var existingCodes = await db.Matters
            .AsNoTracking()
            .Where(m => m.Code.StartsWith("MAT-"))
            .Select(m => m.Code)
            .ToListAsync(ct);

        var maxNumber = 0;
        foreach (var existingCode in existingCodes)
        {
            if (existingCode.Length > 4 &&
                int.TryParse(existingCode.AsSpan(4), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) &&
                parsed > maxNumber)
            {
                maxNumber = parsed;
            }
        }

        return $"MAT-{maxNumber + 1:D4}";
    }

    private static async Task<DomainError?> ValidateReferencesAsync(
        AppDbContext db,
        Guid firmId,
        Guid clientContactId,
        Guid? responsibleAttorneyId,
        Guid? practiceAreaId,
        CancellationToken ct)
    {
        var contactExists = await db.Contacts.AnyAsync(c => c.Id == clientContactId, ct);
        if (!contactExists)
        {
            return DomainError.NotFound("contact.not_found", "Client contact not found.");
        }

        if (responsibleAttorneyId.HasValue)
        {
            var userExists = await db.Users.AnyAsync(
                u => u.Id == responsibleAttorneyId.Value && u.FirmId == firmId,
                ct);
            if (!userExists)
            {
                return DomainError.NotFound("user.not_found", "Responsible attorney not found.");
            }
        }

        if (practiceAreaId.HasValue)
        {
            var practiceAreaExists = await db.PracticeAreas.AnyAsync(p => p.Id == practiceAreaId.Value, ct);
            if (!practiceAreaExists)
            {
                return DomainError.NotFound("practice_area.not_found", "Practice area not found.");
            }
        }

        return null;
    }

    private static async Task<MatterDetailDto?> LoadMatterDetailDtoAsync(
        AppDbContext db,
        Guid id,
        CancellationToken ct)
    {
        var matter = await db.Matters
            .AsNoTracking()
            .Where(m => m.Id == id)
            .Select(m => new
            {
                m.Id,
                m.Code,
                m.Title,
                m.Description,
                m.ClientContactId,
                ClientContactName = m.ClientContact!.DisplayName,
                m.ResponsibleAttorneyId,
                ResponsibleAttorneyName = m.ResponsibleAttorney != null ? m.ResponsibleAttorney.FullName : null,
                m.PracticeAreaId,
                PracticeAreaName = m.PracticeArea != null ? m.PracticeArea.Name : null,
                Status = m.Status.ToString(),
                BillingArrangement = m.BillingArrangement.ToString(),
                m.FlatFeeAmount,
                m.RetainerTarget,
                m.OpenedDate,
                m.ClosedDate,
                m.CreatedAt,
                m.UpdatedAt,
            })
            .SingleOrDefaultAsync(ct);

        if (matter is null)
        {
            return null;
        }

        var parties = await db.MatterParties
            .AsNoTracking()
            .Where(p => p.MatterId == id)
            .OrderBy(p => p.Role)
            .ThenBy(p => p.Name)
            .Select(p => new MatterPartyDto(
                p.Id,
                p.MatterId,
                p.ContactId,
                p.Contact != null ? p.Contact.DisplayName : null,
                p.Name,
                p.Role.ToString(),
                p.Notes,
                p.CreatedAt))
            .ToListAsync(ct);

        return new MatterDetailDto(
            Id: matter.Id,
            Code: matter.Code,
            Title: matter.Title,
            Description: matter.Description,
            ClientContactId: matter.ClientContactId,
            ClientContactName: matter.ClientContactName,
            ResponsibleAttorneyId: matter.ResponsibleAttorneyId,
            ResponsibleAttorneyName: matter.ResponsibleAttorneyName,
            PracticeAreaId: matter.PracticeAreaId,
            PracticeAreaName: matter.PracticeAreaName,
            Status: matter.Status,
            BillingArrangement: matter.BillingArrangement,
            FlatFeeAmount: matter.FlatFeeAmount,
            RetainerTarget: matter.RetainerTarget,
            OpenedDate: matter.OpenedDate,
            ClosedDate: matter.ClosedDate,
            Parties: parties,
            CreatedAt: matter.CreatedAt,
            UpdatedAt: matter.UpdatedAt);
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
