using LexBill.Api.Common.Audit;
using LexBill.Api.Common.Auth;
using LexBill.Api.Common.Errors;
using LexBill.Api.Persistence;
using LexBill.Api.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace LexBill.Api.Features.Conflicts;

public static class ConflictEndpoints
{
    public const double SimilarityThreshold = 0.3;

    public static IEndpointRouteBuilder MapConflictEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/conflicts").WithTags("Conflicts");

        group.MapGet("/search", SearchConflictsAsync)
            .WithName("SearchConflicts")
            .RequireAuthorization(AuthPolicies.AnyMember);

        return app;
    }

    private static async Task<IResult> SearchConflictsAsync(
        string? q,
        AppDbContext db,
        IAuditWriter auditWriter,
        CancellationToken ct)
    {
        var term = q?.Trim();
        if (string.IsNullOrWhiteSpace(term) || term.Length < 2)
        {
            return DomainError.Validation(
                "One or more validation errors occurred.",
                new Dictionary<string, string[]>
                {
                    ["q"] = ["Search query must be at least 2 characters."],
                }).ToHttpResult();
        }

        var pattern = $"%{term}%";

        var contactMatches = await db.Contacts
            .AsNoTracking()
            .Where(c =>
                EF.Functions.ILike(c.DisplayName, pattern) ||
                EF.Functions.TrigramsSimilarity(c.DisplayName, term) >= SimilarityThreshold ||
                (c.Email != null && EF.Functions.ILike(c.Email, pattern)) ||
                (c.OrganizationName != null && (
                    EF.Functions.ILike(c.OrganizationName, pattern) ||
                    EF.Functions.TrigramsSimilarity(c.OrganizationName, term) >= SimilarityThreshold)))
            .Select(c => new
            {
                c.Id,
                c.DisplayName,
                ContactType = c.Type.ToString(),
                c.Email,
                Similarity = EF.Functions.TrigramsSimilarity(c.DisplayName, term),
            })
            .ToListAsync(ct);

        var partyMatches = await db.MatterParties
            .AsNoTracking()
            .Where(mp =>
                EF.Functions.ILike(mp.Name, pattern) ||
                EF.Functions.TrigramsSimilarity(mp.Name, term) >= SimilarityThreshold ||
                (mp.Contact != null && (
                    EF.Functions.ILike(mp.Contact.DisplayName, pattern) ||
                    EF.Functions.TrigramsSimilarity(mp.Contact.DisplayName, term) >= SimilarityThreshold)))
            .Select(mp => new
            {
                mp.Id,
                mp.Name,
                mp.Role,
                mp.MatterId,
                MatterCode = mp.Matter!.Code,
                MatterTitle = mp.Matter.Title,
                Similarity = EF.Functions.TrigramsSimilarity(mp.Name, term),
            })
            .ToListAsync(ct);

        var matches = new List<ConflictMatchDto>(contactMatches.Count + partyMatches.Count);

        foreach (var c in contactMatches)
        {
            matches.Add(new ConflictMatchDto(
                Source: "Contact",
                EntityId: c.Id,
                DisplayName: c.DisplayName,
                ContactType: c.ContactType,
                Email: c.Email,
                MatterId: null,
                MatterCode: null,
                MatterTitle: null,
                PartyRole: null,
                IsOpposingParty: false,
                SimilarityScore: Math.Round(c.Similarity, 4)));
        }

        foreach (var mp in partyMatches)
        {
            matches.Add(new ConflictMatchDto(
                Source: "MatterParty",
                EntityId: mp.Id,
                DisplayName: mp.Name,
                ContactType: null,
                Email: null,
                MatterId: mp.MatterId,
                MatterCode: mp.MatterCode,
                MatterTitle: mp.MatterTitle,
                PartyRole: mp.Role.ToString(),
                IsOpposingParty: mp.Role == MatterPartyRole.OpposingParty,
                SimilarityScore: Math.Round(mp.Similarity, 4)));
        }

        var ordered = matches
            .OrderByDescending(m => m.IsOpposingParty)
            .ThenByDescending(m => m.SimilarityScore)
            .ThenBy(m => m.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var opposingCount = ordered.Count(m => m.IsOpposingParty);

        await auditWriter.WriteAsync(
            new AuditEvent(
                Action: "ConflictCheck.Searched",
                EntityType: "ConflictCheck",
                EntityId: null,
                Metadata: new
                {
                    Query = term,
                    TotalMatches = ordered.Count,
                    OpposingPartyMatchCount = opposingCount,
                }),
            ct);

        return Results.Ok(new ConflictSearchResponse(
            Query: term,
            HasPotentialConflict: ordered.Count > 0,
            TotalMatches: ordered.Count,
            OpposingPartyMatchCount: opposingCount,
            Matches: ordered));
    }
}
