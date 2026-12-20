using FluentValidation;
using LexBill.Api.Persistence.Entities;

namespace LexBill.Api.Features.Payments;

public sealed class CreatePaymentRequestValidator : AbstractValidator<CreatePaymentRequest>
{
    public CreatePaymentRequestValidator()
    {
        RuleFor(x => x.ClientContactId)
            .NotEmpty().WithMessage("Client contact is required.");

        RuleFor(x => x.Amount)
            .GreaterThan(0m).WithMessage("Payment amount must be greater than zero.");

        RuleFor(x => x.Method)
            .NotEmpty().WithMessage("Payment method is required.")
            .Must(m => Enum.TryParse<PaymentMethod>(m, ignoreCase: true, out _))
            .WithMessage("Payment method must be BankTransfer, Check, Card, Cash, or Other.");

        RuleFor(x => x.Reference)
            .MaximumLength(100)
            .When(x => x.Reference is not null);

        RuleFor(x => x.Notes)
            .MaximumLength(2000)
            .When(x => x.Notes is not null);

        RuleForEach(x => x.Allocations)
            .ChildRules(item =>
            {
                item.RuleFor(a => a.InvoiceId).NotEmpty();
                item.RuleFor(a => a.Amount).GreaterThan(0m);
            })
            .When(x => x.Allocations is not null);
    }
}

public sealed class AllocatePaymentRequestValidator : AbstractValidator<AllocatePaymentRequest>
{
    public AllocatePaymentRequestValidator()
    {
        RuleFor(x => x.Allocations)
            .NotNull().WithMessage("At least one invoice allocation is required.")
            .NotEmpty().WithMessage("At least one invoice allocation is required.");

        RuleForEach(x => x.Allocations)
            .ChildRules(item =>
            {
                item.RuleFor(a => a.InvoiceId).NotEmpty();
                item.RuleFor(a => a.Amount).GreaterThan(0m);
            });
    }
}

public sealed class ReverseAllocationRequestValidator : AbstractValidator<ReverseAllocationRequest>
{
    public ReverseAllocationRequestValidator()
    {
        RuleFor(x => x.Reason)
            .MaximumLength(500)
            .When(x => x.Reason is not null);
    }
}
