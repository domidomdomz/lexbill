using LexBill.Api.Domain.Billing;

namespace LexBill.UnitTests.Billing;

public class RateResolverTests
{
    private static readonly Guid MatterA = Guid.NewGuid();
    private static readonly Guid UserA = Guid.NewGuid();
    private static readonly DateOnly Today = new(2026, 12, 20);

    [Fact]
    public void Resolve_prefers_matter_user_override_over_all_others()
    {
        var candidates = new[]
        {
            new RateCandidate(Guid.NewGuid(), 250m, null, null, new DateOnly(2026, 1, 1)),
            new RateCandidate(Guid.NewGuid(), 300m, null, UserA, new DateOnly(2026, 1, 1)),
            new RateCandidate(Guid.NewGuid(), 350m, MatterA, null, new DateOnly(2026, 1, 1)),
            new RateCandidate(Guid.NewGuid(), 425m, MatterA, UserA, new DateOnly(2026, 1, 1)),
        };

        var result = RateResolver.Resolve(candidates, MatterA, UserA, Today);

        Assert.True(result.IsSuccess);
        Assert.Equal(425m, result.Value!.HourlyRate);
        Assert.Equal(RateScope.MatterUserOverride, result.Value.Scope);
    }

    [Fact]
    public void Resolve_falls_back_through_matter_then_user_then_firm_default()
    {
        var firmCard = new RateCandidate(Guid.NewGuid(), 250m, null, null, new DateOnly(2026, 1, 1));
        var userCard = new RateCandidate(Guid.NewGuid(), 300m, null, UserA, new DateOnly(2026, 1, 1));
        var matterCard = new RateCandidate(Guid.NewGuid(), 350m, MatterA, null, new DateOnly(2026, 1, 1));

        var matterResult = RateResolver.Resolve([firmCard, userCard, matterCard], MatterA, UserA, Today);
        Assert.True(matterResult.IsSuccess);
        Assert.Equal(350m, matterResult.Value!.HourlyRate);
        Assert.Equal(RateScope.MatterDefault, matterResult.Value.Scope);

        var userResult = RateResolver.Resolve([firmCard, userCard], MatterA, UserA, Today);
        Assert.True(userResult.IsSuccess);
        Assert.Equal(300m, userResult.Value!.HourlyRate);
        Assert.Equal(RateScope.UserDefault, userResult.Value.Scope);

        var firmResult = RateResolver.Resolve([firmCard], MatterA, UserA, Today);
        Assert.True(firmResult.IsSuccess);
        Assert.Equal(250m, firmResult.Value!.HourlyRate);
        Assert.Equal(RateScope.FirmDefault, firmResult.Value.Scope);
    }

    [Fact]
    public void Resolve_respects_effective_date_window_and_picks_most_recent_effective_from()
    {
        var oldRate = new RateCandidate(Guid.NewGuid(), 250m, null, null, new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31));
        var currentRate = new RateCandidate(Guid.NewGuid(), 275m, null, null, new DateOnly(2026, 1, 1));
        var newerRate = new RateCandidate(Guid.NewGuid(), 310m, null, null, new DateOnly(2026, 6, 1));
        var futureRate = new RateCandidate(Guid.NewGuid(), 400m, null, null, new DateOnly(2027, 1, 1));

        var result = RateResolver.Resolve([oldRate, currentRate, newerRate, futureRate], MatterA, UserA, Today);

        Assert.True(result.IsSuccess);
        Assert.Equal(310m, result.Value!.HourlyRate);
        Assert.Equal(newerRate.RateCardId, result.Value.RateCardId);
    }

    [Fact]
    public void Resolve_returns_422_when_no_rate_matches()
    {
        var result = RateResolver.Resolve([], MatterA, UserA, Today);

        Assert.False(result.IsSuccess);
        Assert.Equal(422, result.Error!.StatusCode);
        Assert.Equal("rate.not_found", result.Error.Code);
    }
}
