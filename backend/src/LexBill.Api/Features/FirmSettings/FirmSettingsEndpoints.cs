using FluentValidation;
using LexBill.Api.Common.Audit;
using LexBill.Api.Common.Auth;
using LexBill.Api.Common.Errors;
using LexBill.Api.Common.Tenancy;
using LexBill.Api.Common.Time;
using LexBill.Api.Persistence;
using LexBill.Api.Persistence.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LexBill.Api.Features.FirmSettings;

public static class FirmSettingsEndpoints
{
    public static IEndpointRouteBuilder MapFirmSettingsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/firm").WithTags("FirmSettings");

        group.MapGet("/settings", GetSettingsAsync)
            .WithName("GetFirmSettings")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapPut("/settings", UpdateSettingsAsync)
            .WithName("UpdateFirmSettings")
            .RequireAuthorization(AuthPolicies.AdminOnly);

        group.MapGet("/practice-areas", ListPracticeAreasAsync)
            .WithName("ListPracticeAreas")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapPost("/practice-areas", CreatePracticeAreaAsync)
            .WithName("CreatePracticeArea")
            .RequireAuthorization(AuthPolicies.AdminOnly);

        group.MapPut("/practice-areas/{id:guid}", UpdatePracticeAreaAsync)
            .WithName("UpdatePracticeArea")
            .RequireAuthorization(AuthPolicies.AdminOnly);

        group.MapDelete("/practice-areas/{id:guid}", DeletePracticeAreaAsync)
            .WithName("DeletePracticeArea")
            .RequireAuthorization(AuthPolicies.AdminOnly);

        group.MapGet("/lead-stages", ListLeadStagesAsync)
            .WithName("ListLeadStages")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapPost("/lead-stages", CreateLeadStageAsync)
            .WithName("CreateLeadStage")
            .RequireAuthorization(AuthPolicies.AdminOnly);

        group.MapPut("/lead-stages/{id:guid}", UpdateLeadStageAsync)
            .WithName("UpdateLeadStage")
            .RequireAuthorization(AuthPolicies.AdminOnly);

        group.MapDelete("/lead-stages/{id:guid}", DeleteLeadStageAsync)
            .WithName("DeleteLeadStage")
            .RequireAuthorization(AuthPolicies.AdminOnly);

        group.MapGet("/users", ListUsersAsync)
            .WithName("ListFirmUsers")
            .RequireAuthorization(AuthPolicies.AdminOnly);

        group.MapPost("/users", CreateUserAsync)
            .WithName("CreateFirmUser")
            .RequireAuthorization(AuthPolicies.AdminOnly);

        group.MapPatch("/users/{id:guid}", UpdateUserAsync)
            .WithName("UpdateFirmUser")
            .RequireAuthorization(AuthPolicies.AdminOnly);

        return app;
    }

    private static async Task<IResult> GetSettingsAsync(
        ITenantContext tenantContext,
        AppDbContext db,
        CancellationToken ct)
    {
        var firmId = tenantContext.RequireFirmId();
        var firm = await db.Firms.AsNoTracking().SingleOrDefaultAsync(f => f.Id == firmId, ct);
        if (firm is null)
        {
            return DomainError.NotFound("firm.not_found", "Firm not found.").ToHttpResult();
        }

        return Results.Ok(ToSettingsResponse(firm));
    }

    private static async Task<IResult> UpdateSettingsAsync(
        UpdateFirmSettingsRequest request,
        IValidator<UpdateFirmSettingsRequest> validator,
        ITenantContext tenantContext,
        AppDbContext db,
        IClock clock,
        IAuditWriter audit,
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
        var firm = await db.Firms.SingleOrDefaultAsync(f => f.Id == firmId, ct);
        if (firm is null)
        {
            return DomainError.NotFound("firm.not_found", "Firm not found.").ToHttpResult();
        }

        firm.Name = request.Name.Trim();
        firm.Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();
        firm.TaxId = string.IsNullOrWhiteSpace(request.TaxId) ? null : request.TaxId.Trim();
        firm.AccentColorHex = request.AccentColorHex.Trim().ToUpperInvariant();
        firm.CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant();
        firm.TaxLabel = request.TaxLabel.Trim();
        firm.TaxPercent = Math.Round(request.TaxPercent, 2, MidpointRounding.AwayFromZero);
        firm.TimeIncrementHours = request.TimeIncrementHours;
        firm.InvoicePrefix = request.InvoicePrefix.Trim();
        firm.PaymentTermsDays = request.PaymentTermsDays;
        firm.PaymentInstructions = string.IsNullOrWhiteSpace(request.PaymentInstructions)
            ? null
            : request.PaymentInstructions.Trim();
        firm.UpdatedAt = clock.UtcNow;

        await db.SaveChangesAsync(ct);

        await audit.WriteAsync(
            new AuditEvent(
                "firm_settings.updated",
                nameof(Firm),
                firm.Id,
                new
                {
                    firm.Name,
                    firm.CurrencyCode,
                    firm.TaxLabel,
                    firm.TaxPercent,
                    firm.TimeIncrementHours,
                    firm.InvoicePrefix,
                    firm.PaymentTermsDays,
                    firm.AccentColorHex,
                }),
            ct);

        return Results.Ok(ToSettingsResponse(firm));
    }

    private static async Task<IResult> ListPracticeAreasAsync(
        AppDbContext db,
        CancellationToken ct)
    {
        var items = await db.PracticeAreas
            .AsNoTracking()
            .OrderBy(x => x.SortOrder)
            .ThenBy(x => x.Name)
            .Select(x => new PracticeAreaDto(x.Id, x.Name, x.IsActive, x.SortOrder))
            .ToListAsync(ct);

        return Results.Ok(items);
    }

    private static async Task<IResult> CreatePracticeAreaAsync(
        UpsertPracticeAreaRequest request,
        IValidator<UpsertPracticeAreaRequest> validator,
        AppDbContext db,
        IClock clock,
        IAuditWriter audit,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return DomainError.Validation(
                "One or more validation errors occurred.",
                new Dictionary<string, string[]>(validation.ToDictionary())).ToHttpResult();
        }

        var trimmedName = request.Name.Trim();
        var duplicate = await db.PracticeAreas
            .AnyAsync(x => EF.Functions.ILike(x.Name, trimmedName), ct);
        if (duplicate)
        {
            return DomainError.Conflict(
                "practice_area.duplicate_name",
                "A practice area with this name already exists.").ToHttpResult();
        }

        var entity = new PracticeArea
        {
            Id = Guid.NewGuid(),
            Name = trimmedName,
            IsActive = request.IsActive,
            SortOrder = request.SortOrder,
            CreatedAt = clock.UtcNow,
        };

        db.PracticeAreas.Add(entity);
        await db.SaveChangesAsync(ct);

        await audit.WriteAsync(
            new AuditEvent(
                "practice_area.created",
                nameof(PracticeArea),
                entity.Id,
                new { entity.Name, entity.IsActive, entity.SortOrder }),
            ct);

        var dto = new PracticeAreaDto(entity.Id, entity.Name, entity.IsActive, entity.SortOrder);
        return Results.Created($"/api/firm/practice-areas/{entity.Id}", dto);
    }

    private static async Task<IResult> UpdatePracticeAreaAsync(
        Guid id,
        UpsertPracticeAreaRequest request,
        IValidator<UpsertPracticeAreaRequest> validator,
        AppDbContext db,
        IAuditWriter audit,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return DomainError.Validation(
                "One or more validation errors occurred.",
                new Dictionary<string, string[]>(validation.ToDictionary())).ToHttpResult();
        }

        var entity = await db.PracticeAreas.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (entity is null)
        {
            return DomainError.NotFound("practice_area.not_found", "Practice area not found.").ToHttpResult();
        }

        var trimmedName = request.Name.Trim();
        var duplicate = await db.PracticeAreas
            .AnyAsync(x => x.Id != id && EF.Functions.ILike(x.Name, trimmedName), ct);
        if (duplicate)
        {
            return DomainError.Conflict(
                "practice_area.duplicate_name",
                "A practice area with this name already exists.").ToHttpResult();
        }

        entity.Name = trimmedName;
        entity.IsActive = request.IsActive;
        entity.SortOrder = request.SortOrder;

        await db.SaveChangesAsync(ct);

        await audit.WriteAsync(
            new AuditEvent(
                "practice_area.updated",
                nameof(PracticeArea),
                entity.Id,
                new { entity.Name, entity.IsActive, entity.SortOrder }),
            ct);

        return Results.Ok(new PracticeAreaDto(entity.Id, entity.Name, entity.IsActive, entity.SortOrder));
    }

    private static async Task<IResult> DeletePracticeAreaAsync(
        Guid id,
        AppDbContext db,
        IAuditWriter audit,
        CancellationToken ct)
    {
        var entity = await db.PracticeAreas.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (entity is null)
        {
            return DomainError.NotFound("practice_area.not_found", "Practice area not found.").ToHttpResult();
        }

        var name = entity.Name;
        db.PracticeAreas.Remove(entity);
        await db.SaveChangesAsync(ct);

        await audit.WriteAsync(
            new AuditEvent("practice_area.deleted", nameof(PracticeArea), id, new { Name = name }),
            ct);

        return Results.NoContent();
    }

    private static async Task<IResult> ListLeadStagesAsync(
        AppDbContext db,
        CancellationToken ct)
    {
        var items = await db.LeadStages
            .AsNoTracking()
            .OrderBy(x => x.SortOrder)
            .ThenBy(x => x.Name)
            .Select(x => new LeadStageDto(x.Id, x.Name, x.SortOrder, x.IsWon, x.IsLost))
            .ToListAsync(ct);

        return Results.Ok(items);
    }

    private static async Task<IResult> CreateLeadStageAsync(
        UpsertLeadStageRequest request,
        IValidator<UpsertLeadStageRequest> validator,
        AppDbContext db,
        IClock clock,
        IAuditWriter audit,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return DomainError.Validation(
                "One or more validation errors occurred.",
                new Dictionary<string, string[]>(validation.ToDictionary())).ToHttpResult();
        }

        var trimmedName = request.Name.Trim();
        var duplicate = await db.LeadStages
            .AnyAsync(x => EF.Functions.ILike(x.Name, trimmedName), ct);
        if (duplicate)
        {
            return DomainError.Conflict(
                "lead_stage.duplicate_name",
                "A lead stage with this name already exists.").ToHttpResult();
        }

        var entity = new LeadStage
        {
            Id = Guid.NewGuid(),
            Name = trimmedName,
            SortOrder = request.SortOrder,
            IsWon = request.IsWon,
            IsLost = request.IsLost,
            CreatedAt = clock.UtcNow,
        };

        db.LeadStages.Add(entity);
        await db.SaveChangesAsync(ct);

        await audit.WriteAsync(
            new AuditEvent(
                "lead_stage.created",
                nameof(LeadStage),
                entity.Id,
                new { entity.Name, entity.SortOrder, entity.IsWon, entity.IsLost }),
            ct);

        var dto = new LeadStageDto(entity.Id, entity.Name, entity.SortOrder, entity.IsWon, entity.IsLost);
        return Results.Created($"/api/firm/lead-stages/{entity.Id}", dto);
    }

    private static async Task<IResult> UpdateLeadStageAsync(
        Guid id,
        UpsertLeadStageRequest request,
        IValidator<UpsertLeadStageRequest> validator,
        AppDbContext db,
        IAuditWriter audit,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return DomainError.Validation(
                "One or more validation errors occurred.",
                new Dictionary<string, string[]>(validation.ToDictionary())).ToHttpResult();
        }

        var entity = await db.LeadStages.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (entity is null)
        {
            return DomainError.NotFound("lead_stage.not_found", "Lead stage not found.").ToHttpResult();
        }

        var trimmedName = request.Name.Trim();
        var duplicate = await db.LeadStages
            .AnyAsync(x => x.Id != id && EF.Functions.ILike(x.Name, trimmedName), ct);
        if (duplicate)
        {
            return DomainError.Conflict(
                "lead_stage.duplicate_name",
                "A lead stage with this name already exists.").ToHttpResult();
        }

        entity.Name = trimmedName;
        entity.SortOrder = request.SortOrder;
        entity.IsWon = request.IsWon;
        entity.IsLost = request.IsLost;

        await db.SaveChangesAsync(ct);

        await audit.WriteAsync(
            new AuditEvent(
                "lead_stage.updated",
                nameof(LeadStage),
                entity.Id,
                new { entity.Name, entity.SortOrder, entity.IsWon, entity.IsLost }),
            ct);

        return Results.Ok(new LeadStageDto(entity.Id, entity.Name, entity.SortOrder, entity.IsWon, entity.IsLost));
    }

    private static async Task<IResult> DeleteLeadStageAsync(
        Guid id,
        AppDbContext db,
        IAuditWriter audit,
        CancellationToken ct)
    {
        var entity = await db.LeadStages.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (entity is null)
        {
            return DomainError.NotFound("lead_stage.not_found", "Lead stage not found.").ToHttpResult();
        }

        var name = entity.Name;
        db.LeadStages.Remove(entity);
        await db.SaveChangesAsync(ct);

        await audit.WriteAsync(
            new AuditEvent("lead_stage.deleted", nameof(LeadStage), id, new { Name = name }),
            ct);

        return Results.NoContent();
    }

    private static async Task<IResult> ListUsersAsync(
        ITenantContext tenantContext,
        AppDbContext db,
        CancellationToken ct)
    {
        var firmId = tenantContext.RequireFirmId();
        var users = await db.Users
            .AsNoTracking()
            .Where(u => u.FirmId == firmId)
            .OrderBy(u => u.FullName)
            .ThenBy(u => u.Email)
            .Select(u => new FirmUserDto(
                u.Id,
                u.FullName,
                u.Email ?? string.Empty,
                u.Role,
                u.IsActive,
                u.CreatedAt))
            .ToListAsync(ct);

        return Results.Ok(users);
    }

    private static async Task<IResult> CreateUserAsync(
        CreateFirmUserRequest request,
        IValidator<CreateFirmUserRequest> validator,
        ITenantContext tenantContext,
        AppDbContext db,
        UserManager<AppUser> userManager,
        IClock clock,
        IAuditWriter audit,
        CancellationToken ct)
    {
        var firmId = tenantContext.RequireFirmId();
        var firm = await db.Firms.AsNoTracking().SingleOrDefaultAsync(f => f.Id == firmId, ct);
        if (firm is null)
        {
            return DomainError.NotFound("firm.not_found", "Firm not found.").ToHttpResult();
        }

        if (firm.IsDemo)
        {
            return DomainError.Forbidden(
                "demo.users_locked",
                "Demo firm accounts cannot be created or modified.").ToHttpResult();
        }

        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return DomainError.Validation(
                "One or more validation errors occurred.",
                new Dictionary<string, string[]>(validation.ToDictionary())).ToHttpResult();
        }

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        if (await userManager.FindByEmailAsync(normalizedEmail) is not null)
        {
            return DomainError.Conflict(
                "firm_user.email_in_use",
                "A user with this email address already exists.").ToHttpResult();
        }

        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            FirmId = firmId,
            UserName = normalizedEmail,
            Email = normalizedEmail,
            FullName = request.FullName.Trim(),
            Role = request.Role,
            IsActive = true,
            CreatedAt = clock.UtcNow,
        };

        var createResult = await userManager.CreateAsync(user, request.Password);
        if (!createResult.Succeeded)
        {
            if (createResult.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName"))
            {
                return DomainError.Conflict(
                    "firm_user.email_in_use",
                    "A user with this email address already exists.").ToHttpResult();
            }

            var fieldErrors = new Dictionary<string, string[]>
            {
                ["password"] = createResult.Errors.Select(e => e.Description).ToArray(),
            };
            return DomainError.Validation("Unable to create user account.", fieldErrors).ToHttpResult();
        }

        await audit.WriteAsync(
            new AuditEvent(
                "firm_user.created",
                nameof(AppUser),
                user.Id,
                new { user.FullName, user.Email, user.Role }),
            ct);

        var dto = new FirmUserDto(
            user.Id,
            user.FullName,
            user.Email ?? string.Empty,
            user.Role,
            user.IsActive,
            user.CreatedAt);
        return Results.Created($"/api/firm/users/{user.Id}", dto);
    }

    private static async Task<IResult> UpdateUserAsync(
        Guid id,
        UpdateFirmUserRequest request,
        IValidator<UpdateFirmUserRequest> validator,
        ITenantContext tenantContext,
        AppDbContext db,
        IAuditWriter audit,
        CancellationToken ct)
    {
        var firmId = tenantContext.RequireFirmId();
        var currentUserId = tenantContext.RequireUserId();

        var firm = await db.Firms.AsNoTracking().SingleOrDefaultAsync(f => f.Id == firmId, ct);
        if (firm is null)
        {
            return DomainError.NotFound("firm.not_found", "Firm not found.").ToHttpResult();
        }

        if (firm.IsDemo)
        {
            return DomainError.Forbidden(
                "demo.users_locked",
                "Demo firm accounts cannot be created or modified.").ToHttpResult();
        }

        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return DomainError.Validation(
                "One or more validation errors occurred.",
                new Dictionary<string, string[]>(validation.ToDictionary())).ToHttpResult();
        }

        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == id && u.FirmId == firmId, ct);
        if (user is null)
        {
            return DomainError.NotFound("firm_user.not_found", "User not found.").ToHttpResult();
        }

        if (user.Id == currentUserId)
        {
            if (request.IsActive == false)
            {
                return DomainError.Unprocessable(
                    "firm_user.cannot_deactivate_self",
                    "You cannot deactivate your own account.").ToHttpResult();
            }

            if (request.Role is not null && request.Role != AuthPolicies.FirmAdmin)
            {
                return DomainError.Unprocessable(
                    "firm_user.cannot_demote_self",
                    "You cannot remove your own FirmAdmin role.").ToHttpResult();
            }
        }

        if (request.Role is not null)
        {
            user.Role = request.Role;
        }

        if (request.IsActive.HasValue)
        {
            user.IsActive = request.IsActive.Value;
        }

        if (request.FullName is not null)
        {
            user.FullName = request.FullName.Trim();
        }

        await db.SaveChangesAsync(ct);

        await audit.WriteAsync(
            new AuditEvent(
                "firm_user.updated",
                nameof(AppUser),
                user.Id,
                new { user.FullName, user.Role, user.IsActive }),
            ct);

        return Results.Ok(new FirmUserDto(
            user.Id,
            user.FullName,
            user.Email ?? string.Empty,
            user.Role,
            user.IsActive,
            user.CreatedAt));
    }

    private static FirmSettingsResponse ToSettingsResponse(Firm firm) => new(
        Id: firm.Id,
        Name: firm.Name,
        Address: firm.Address,
        TaxId: firm.TaxId,
        LogoAttachmentId: firm.LogoAttachmentId,
        AccentColorHex: firm.AccentColorHex,
        CurrencyCode: firm.CurrencyCode,
        TaxLabel: firm.TaxLabel,
        TaxPercent: firm.TaxPercent,
        TimeIncrementHours: firm.TimeIncrementHours,
        InvoicePrefix: firm.InvoicePrefix,
        PaymentTermsDays: firm.PaymentTermsDays,
        PaymentInstructions: firm.PaymentInstructions,
        IsDemo: firm.IsDemo,
        UpdatedAt: firm.UpdatedAt);
}
