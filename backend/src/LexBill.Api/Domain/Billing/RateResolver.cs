using LexBill.Api.Common.Errors;

namespace LexBill.Api.Domain.Billing;

public enum RateScope
{
    FirmDefault = 0,
    UserDefault = 1,
    MatterDefault = 2,
    MatterUserOverride = 3,
}

public sealed record RateCandidate(
    Guid RateCardId,
    decimal HourlyRate,
    Guid? MatterId,
    Guid? UserId,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo = null);

public sealed record ResolvedRate(
    Guid RateCardId,
    decimal HourlyRate,
    RateScope Scope);

public static class RateResolver
{
    public static Result<ResolvedRate> Resolve(
        IReadOnlyCollection<RateCandidate> candidates,
        Guid matterId,
        Guid userId,
        DateOnly asOfDate)
    {
        var active = candidates
            .Where(c => c.EffectiveFrom <= asOfDate && (c.EffectiveTo is null || c.EffectiveTo >= asOfDate))
            .ToList();

        var match =
            PickBest(active.Where(c => c.MatterId == matterId && c.UserId == userId), RateScope.MatterUserOverride)
            ?? PickBest(active.Where(c => c.MatterId == matterId && c.UserId is null), RateScope.MatterDefault)
            ?? PickBest(active.Where(c => c.MatterId is null && c.UserId == userId), RateScope.UserDefault)
            ?? PickBest(active.Where(c => c.MatterId is null && c.UserId is null), RateScope.FirmDefault);

        if (match is null)
        {
            return Result<ResolvedRate>.Failure(
                DomainError.Unprocessable(
                    "rate.not_found",
                    "No applicable billing rate was found for this matter, user, and date. Configure a firm, user, or matter rate card."));
        }

        return Result<ResolvedRate>.Success(match);
    }

    private static ResolvedRate? PickBest(IEnumerable<RateCandidate> matches, RateScope scope)
    {
        var best = matches
            .OrderByDescending(c => c.EffectiveFrom)
            .FirstOrDefault();

        return best is null
            ? null
            : new ResolvedRate(best.RateCardId, Money.RoundStorage(best.HourlyRate), scope);
    }
}
