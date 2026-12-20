using FluentValidation;
using LexBill.Api.Persistence.Entities;

namespace LexBill.Api.Features.Contacts;

public sealed class UpsertContactValidator : AbstractValidator<UpsertContactRequest>
{
    public UpsertContactValidator()
    {
        RuleFor(x => x.Type)
            .NotEmpty()
            .Must(t => t is not null && Enum.TryParse<ContactType>(t.Trim(), ignoreCase: false, out _))
            .WithMessage("Type must be 'Person' or 'Organization'.");

        When(x => string.Equals(x.Type?.Trim(), nameof(ContactType.Person), StringComparison.Ordinal), () =>
        {
            RuleFor(x => x.FirstName)
                .NotEmpty()
                .MaximumLength(100);

            RuleFor(x => x.LastName)
                .NotEmpty()
                .MaximumLength(100);

            RuleFor(x => x.OrganizationName)
                .MaximumLength(200);
        });

        When(x => string.Equals(x.Type?.Trim(), nameof(ContactType.Organization), StringComparison.Ordinal), () =>
        {
            RuleFor(x => x.OrganizationName)
                .NotEmpty()
                .MaximumLength(200);

            RuleFor(x => x.FirstName)
                .MaximumLength(100);

            RuleFor(x => x.LastName)
                .MaximumLength(100);
        });

        When(x => !string.IsNullOrWhiteSpace(x.Email), () =>
        {
            RuleFor(x => x.Email)
                .EmailAddress()
                .MaximumLength(256);
        });

        RuleFor(x => x.Phone)
            .MaximumLength(50);

        RuleFor(x => x.Address)
            .MaximumLength(500);

        RuleFor(x => x.Notes)
            .MaximumLength(2000);
    }
}
