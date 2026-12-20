using FluentValidation;

namespace LexBill.Api.Features.Invoices;

public sealed class ManualInvoiceLineRequestValidator : AbstractValidator<ManualInvoiceLineRequest>
{
    public ManualInvoiceLineRequestValidator()
    {
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.Quantity).GreaterThan(0m).LessThanOrEqualTo(100_000m);
        RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0m).LessThanOrEqualTo(100_000_000m);
    }
}

public sealed class CreateDraftInvoiceRequestValidator : AbstractValidator<CreateDraftInvoiceRequest>
{
    public CreateDraftInvoiceRequestValidator()
    {
        RuleFor(x => x.MatterId).NotEmpty();
        RuleFor(x => x.DiscountAmount).GreaterThanOrEqualTo(0m);
        RuleFor(x => x.TaxPercent).InclusiveBetween(0m, 100m).When(x => x.TaxPercent.HasValue);
        RuleFor(x => x.Notes).MaximumLength(4000).When(x => x.Notes is not null);
        RuleFor(x => x.PaymentInstructions).MaximumLength(2000).When(x => x.PaymentInstructions is not null);

        RuleFor(x => x)
            .Must(x =>
                (x.TimeEntryIds?.Count ?? 0) +
                (x.ExpenseIds?.Count ?? 0) +
                (x.ManualLines?.Count ?? 0) > 0)
            .WithMessage("At least one time entry, expense, or manual line is required.");

        RuleFor(x => x.DueDate)
            .GreaterThanOrEqualTo(x => x.IssueDate!.Value)
            .When(x => x.IssueDate.HasValue && x.DueDate.HasValue)
            .WithMessage("Due date cannot be earlier than issue date.");

        RuleForEach(x => x.ManualLines)
            .SetValidator(new ManualInvoiceLineRequestValidator())
            .When(x => x.ManualLines is not null);
    }
}

public sealed class UpdateDraftInvoiceRequestValidator : AbstractValidator<UpdateDraftInvoiceRequest>
{
    public UpdateDraftInvoiceRequestValidator()
    {
        RuleFor(x => x.DueDate)
            .GreaterThanOrEqualTo(x => x.IssueDate)
            .WithMessage("Due date cannot be earlier than issue date.");

        RuleFor(x => x.DiscountAmount).GreaterThanOrEqualTo(0m);
        RuleFor(x => x.TaxPercent).InclusiveBetween(0m, 100m).When(x => x.TaxPercent.HasValue);
        RuleFor(x => x.Notes).MaximumLength(4000).When(x => x.Notes is not null);
        RuleFor(x => x.PaymentInstructions).MaximumLength(2000).When(x => x.PaymentInstructions is not null);
    }
}
