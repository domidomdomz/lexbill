using FluentValidation;
using LexBill.Api.Persistence.Entities;

namespace LexBill.Api.Features.Matters;

public sealed class UpsertMatterValidator : AbstractValidator<UpsertMatterRequest>
{
    public UpsertMatterValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.Description)
            .MaximumLength(2000);

        RuleFor(x => x.ClientContactId)
            .NotEmpty();

        RuleFor(x => x.Status)
            .Must(BeValidMatterStatus)
            .When(x => !string.IsNullOrWhiteSpace(x.Status))
            .WithMessage("Status must be Open, OnHold, or Closed.");

        RuleFor(x => x.BillingArrangement)
            .NotEmpty()
            .Must(BeValidBillingArrangement)
            .WithMessage("BillingArrangement must be Hourly, FlatFee, or Retainer.");

        RuleFor(x => x.FlatFeeAmount)
            .GreaterThanOrEqualTo(0m)
            .When(x => x.FlatFeeAmount.HasValue);

        RuleFor(x => x.RetainerTarget)
            .GreaterThanOrEqualTo(0m)
            .When(x => x.RetainerTarget.HasValue);
    }

    private static bool BeValidMatterStatus(string? value) =>
        !string.IsNullOrWhiteSpace(value) &&
        Enum.TryParse<MatterStatus>(value.Trim(), ignoreCase: true, out _);

    private static bool BeValidBillingArrangement(string? value) =>
        !string.IsNullOrWhiteSpace(value) &&
        Enum.TryParse<BillingArrangement>(value.Trim(), ignoreCase: true, out _);
}

public sealed class UpsertMatterPartyValidator : AbstractValidator<UpsertMatterPartyRequest>
{
    public UpsertMatterPartyValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.Role)
            .NotEmpty()
            .Must(BeValidPartyRole)
            .WithMessage("Role must be Client, OpposingParty, OpposingCounsel, Witness, or Other.");

        RuleFor(x => x.Notes)
            .MaximumLength(1000);
    }

    private static bool BeValidPartyRole(string? value) =>
        !string.IsNullOrWhiteSpace(value) &&
        Enum.TryParse<MatterPartyRole>(value.Trim(), ignoreCase: true, out _);
}

public sealed class ConvertLeadToMatterValidator : AbstractValidator<ConvertLeadToMatterRequest>
{
    public ConvertLeadToMatterValidator()
    {
        RuleFor(x => x.Title)
            .MaximumLength(200)
            .When(x => !string.IsNullOrWhiteSpace(x.Title));

        RuleFor(x => x.Description)
            .MaximumLength(2000);

        RuleFor(x => x.BillingArrangement)
            .Must(BeValidBillingArrangement)
            .When(x => !string.IsNullOrWhiteSpace(x.BillingArrangement))
            .WithMessage("BillingArrangement must be Hourly, FlatFee, or Retainer.");

        RuleFor(x => x.FlatFeeAmount)
            .GreaterThanOrEqualTo(0m)
            .When(x => x.FlatFeeAmount.HasValue);

        RuleFor(x => x.RetainerTarget)
            .GreaterThanOrEqualTo(0m)
            .When(x => x.RetainerTarget.HasValue);
    }

    private static bool BeValidBillingArrangement(string? value) =>
        !string.IsNullOrWhiteSpace(value) &&
        Enum.TryParse<BillingArrangement>(value.Trim(), ignoreCase: true, out _);
}
