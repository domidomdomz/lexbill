using FluentValidation;

namespace LexBill.Api.Features.Rates;

public sealed class UpsertRateCardValidator : AbstractValidator<UpsertRateCardRequest>
{
    public UpsertRateCardValidator()
    {
        RuleFor(x => x.HourlyRate)
            .GreaterThanOrEqualTo(0m);

        RuleFor(x => x.EffectiveFrom)
            .NotEmpty();

        RuleFor(x => x.EffectiveTo)
            .GreaterThanOrEqualTo(x => x.EffectiveFrom)
            .When(x => x.EffectiveTo.HasValue)
            .WithMessage("EffectiveTo must be on or after EffectiveFrom.");

        RuleFor(x => x.Notes)
            .MaximumLength(500);
    }
}
