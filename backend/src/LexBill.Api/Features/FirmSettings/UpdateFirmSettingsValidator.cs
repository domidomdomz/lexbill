using System.Text.RegularExpressions;
using FluentValidation;
using LexBill.Api.Common.Auth;

namespace LexBill.Api.Features.FirmSettings;

public sealed partial class UpdateFirmSettingsValidator : AbstractValidator<UpdateFirmSettingsRequest>
{
    public UpdateFirmSettingsValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.Address)
            .MaximumLength(500);

        RuleFor(x => x.TaxId)
            .MaximumLength(100);

        RuleFor(x => x.AccentColorHex)
            .NotEmpty()
            .Must(v => v is not null && HexColorRegex().IsMatch(v.Trim()))
            .WithMessage("AccentColorHex must be a valid #RRGGBB hex color.");

        RuleFor(x => x.CurrencyCode)
            .NotEmpty()
            .Must(v => v is not null && CurrencyCodeRegex().IsMatch(v.Trim().ToUpperInvariant()))
            .WithMessage("CurrencyCode must be a 3-letter ISO 4217 code.");

        RuleFor(x => x.TaxLabel)
            .NotEmpty()
            .MaximumLength(50);

        RuleFor(x => x.TaxPercent)
            .InclusiveBetween(0m, 100m);

        RuleFor(x => x.TimeIncrementHours)
            .Must(v => v == 0.10m || v == 0.25m)
            .WithMessage("TimeIncrementHours must be 0.10 or 0.25.");

        RuleFor(x => x.InvoicePrefix)
            .NotEmpty()
            .MaximumLength(20);

        RuleFor(x => x.PaymentTermsDays)
            .InclusiveBetween(0, 365);

        RuleFor(x => x.PaymentInstructions)
            .MaximumLength(2000);
    }

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex HexColorRegex();

    [GeneratedRegex("^[A-Z]{3}$")]
    private static partial Regex CurrencyCodeRegex();
}

public sealed class UpsertPracticeAreaValidator : AbstractValidator<UpsertPracticeAreaRequest>
{
    public UpsertPracticeAreaValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.SortOrder)
            .GreaterThanOrEqualTo(0);
    }
}

public sealed class UpsertLeadStageValidator : AbstractValidator<UpsertLeadStageRequest>
{
    public UpsertLeadStageValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.SortOrder)
            .GreaterThanOrEqualTo(0);

        RuleFor(x => x)
            .Must(x => !(x.IsWon && x.IsLost))
            .WithMessage("A lead stage cannot be both Won and Lost.");
    }
}

public sealed class CreateFirmUserValidator : AbstractValidator<CreateFirmUserRequest>
{
    private static readonly HashSet<string> ValidRoles =
    [
        AuthPolicies.FirmAdmin,
        AuthPolicies.Attorney,
        AuthPolicies.Billing,
        AuthPolicies.Staff,
    ];

    public CreateFirmUserValidator()
    {
        RuleFor(x => x.FullName)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.Email)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(256);

        RuleFor(x => x.Password)
            .NotEmpty()
            .MinimumLength(8)
            .MaximumLength(128);

        RuleFor(x => x.Role)
            .NotEmpty()
            .Must(r => r is not null && ValidRoles.Contains(r))
            .WithMessage("Role must be one of: FirmAdmin, Attorney, Billing, Staff.");
    }
}

public sealed class UpdateFirmUserValidator : AbstractValidator<UpdateFirmUserRequest>
{
    private static readonly HashSet<string> ValidRoles =
    [
        AuthPolicies.FirmAdmin,
        AuthPolicies.Attorney,
        AuthPolicies.Billing,
        AuthPolicies.Staff,
    ];

    public UpdateFirmUserValidator()
    {
        When(x => x.Role is not null, () =>
        {
            RuleFor(x => x.Role)
                .Must(r => r is not null && ValidRoles.Contains(r))
                .WithMessage("Role must be one of: FirmAdmin, Attorney, Billing, Staff.");
        });

        When(x => x.FullName is not null, () =>
        {
            RuleFor(x => x.FullName)
                .NotEmpty()
                .MaximumLength(200);
        });
    }
}
