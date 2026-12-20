using FluentValidation;
using LexBill.Api.Common.Auth;
using LexBill.Api.Common.Errors;
using LexBill.Api.Common.Time;
using LexBill.Api.Persistence;
using LexBill.Api.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace LexBill.Api.Features.Contacts;

public static class ContactEndpoints
{
    public static IEndpointRouteBuilder MapContactEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/contacts").WithTags("Contacts");

        group.MapGet("/", ListContactsAsync)
            .WithName("ListContacts")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapGet("/{id:guid}", GetContactAsync)
            .WithName("GetContact")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapPost("/", CreateContactAsync)
            .WithName("CreateContact")
            .RequireAuthorization(AuthPolicies.ContactsWrite);

        group.MapPut("/{id:guid}", UpdateContactAsync)
            .WithName("UpdateContact")
            .RequireAuthorization(AuthPolicies.ContactsWrite);

        group.MapDelete("/{id:guid}", DeleteContactAsync)
            .WithName("DeleteContact")
            .RequireAuthorization(AuthPolicies.ContactsWrite);

        return app;
    }

    private static async Task<IResult> ListContactsAsync(
        AppDbContext db,
        string? q,
        string? type,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        var normalizedPage = Math.Max(1, page);
        var normalizedPageSize = Math.Clamp(pageSize, 1, 100);

        IQueryable<Contact> query = db.Contacts.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(type) &&
            Enum.TryParse<ContactType>(type.Trim(), ignoreCase: true, out var parsedType))
        {
            query = query.Where(c => c.Type == parsedType);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var pattern = $"%{q.Trim()}%";
            query = query.Where(c =>
                EF.Functions.ILike(c.DisplayName, pattern) ||
                (c.FirstName != null && EF.Functions.ILike(c.FirstName, pattern)) ||
                (c.LastName != null && EF.Functions.ILike(c.LastName, pattern)) ||
                (c.OrganizationName != null && EF.Functions.ILike(c.OrganizationName, pattern)) ||
                (c.Email != null && EF.Functions.ILike(c.Email, pattern)) ||
                (c.Phone != null && EF.Functions.ILike(c.Phone, pattern)));
        }

        var totalCount = await query.CountAsync(ct);
        var totalPages = totalCount == 0
            ? 0
            : (int)Math.Ceiling(totalCount / (double)normalizedPageSize);

        var items = await query
            .OrderBy(c => c.DisplayName)
            .ThenBy(c => c.Id)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .Select(c => new ContactDto(
                c.Id,
                c.Type.ToString(),
                c.DisplayName,
                c.FirstName,
                c.LastName,
                c.OrganizationName,
                c.Email,
                c.Phone,
                c.Address,
                c.Notes,
                c.CreatedAt,
                c.UpdatedAt))
            .ToListAsync(ct);

        return Results.Ok(new PagedContactsResponse(
            Items: items,
            Page: normalizedPage,
            PageSize: normalizedPageSize,
            TotalCount: totalCount,
            TotalPages: totalPages));
    }

    private static async Task<IResult> GetContactAsync(
        Guid id,
        AppDbContext db,
        CancellationToken ct)
    {
        var contact = await db.Contacts
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == id, ct);

        if (contact is null)
        {
            return DomainError.NotFound("contact.not_found", "Contact not found.").ToHttpResult();
        }

        return Results.Ok(ToDto(contact));
    }

    private static async Task<IResult> CreateContactAsync(
        UpsertContactRequest request,
        IValidator<UpsertContactRequest> validator,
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

        var contactType = Enum.Parse<ContactType>(request.Type.Trim(), ignoreCase: false);
        var now = clock.UtcNow;
        var entity = new Contact
        {
            Id = Guid.NewGuid(),
            Type = contactType,
            FirstName = NormalizeOptional(request.FirstName),
            LastName = NormalizeOptional(request.LastName),
            OrganizationName = NormalizeOptional(request.OrganizationName),
            Email = NormalizeOptional(request.Email),
            Phone = NormalizeOptional(request.Phone),
            Address = NormalizeOptional(request.Address),
            Notes = NormalizeOptional(request.Notes),
            CreatedAt = now,
            UpdatedAt = now,
        };
        entity.DisplayName = ComputeDisplayName(entity);

        db.Contacts.Add(entity);
        await db.SaveChangesAsync(ct);

        return Results.Created($"/api/contacts/{entity.Id}", ToDto(entity));
    }

    private static async Task<IResult> UpdateContactAsync(
        Guid id,
        UpsertContactRequest request,
        IValidator<UpsertContactRequest> validator,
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

        var entity = await db.Contacts.SingleOrDefaultAsync(c => c.Id == id, ct);
        if (entity is null)
        {
            return DomainError.NotFound("contact.not_found", "Contact not found.").ToHttpResult();
        }

        entity.Type = Enum.Parse<ContactType>(request.Type.Trim(), ignoreCase: false);
        entity.FirstName = NormalizeOptional(request.FirstName);
        entity.LastName = NormalizeOptional(request.LastName);
        entity.OrganizationName = NormalizeOptional(request.OrganizationName);
        entity.Email = NormalizeOptional(request.Email);
        entity.Phone = NormalizeOptional(request.Phone);
        entity.Address = NormalizeOptional(request.Address);
        entity.Notes = NormalizeOptional(request.Notes);
        entity.DisplayName = ComputeDisplayName(entity);
        entity.UpdatedAt = clock.UtcNow;

        await db.SaveChangesAsync(ct);

        return Results.Ok(ToDto(entity));
    }

    private static async Task<IResult> DeleteContactAsync(
        Guid id,
        AppDbContext db,
        CancellationToken ct)
    {
        var entity = await db.Contacts.SingleOrDefaultAsync(c => c.Id == id, ct);
        if (entity is null)
        {
            return DomainError.NotFound("contact.not_found", "Contact not found.").ToHttpResult();
        }

        db.Contacts.Remove(entity);
        await db.SaveChangesAsync(ct);

        return Results.NoContent();
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string ComputeDisplayName(Contact contact) =>
        contact.Type == ContactType.Organization
            ? contact.OrganizationName ?? string.Empty
            : $"{contact.FirstName} {contact.LastName}".Trim();

    private static ContactDto ToDto(Contact c) => new(
        Id: c.Id,
        Type: c.Type.ToString(),
        DisplayName: c.DisplayName,
        FirstName: c.FirstName,
        LastName: c.LastName,
        OrganizationName: c.OrganizationName,
        Email: c.Email,
        Phone: c.Phone,
        Address: c.Address,
        Notes: c.Notes,
        CreatedAt: c.CreatedAt,
        UpdatedAt: c.UpdatedAt);
}
