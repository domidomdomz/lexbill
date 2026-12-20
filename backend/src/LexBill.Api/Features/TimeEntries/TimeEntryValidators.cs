using FluentValidation;

namespace LexBill.Api.Features.TimeEntries;

public sealed class CreateTimeEntryValidator : AbstractValidator<CreateTimeEntryRequest>
{
    public CreateTimeEntryValidator()
    {
        RuleFor(x => x.MatterId)
            .NotEmpty().WithMessage("MatterId is required.");

        RuleFor(x => x.Hours)
            .GreaterThan(0m).WithMessage("Hours must be greater than zero.")
            .LessThanOrEqualTo(24m).WithMessage("Hours cannot exceed 24 in a single entry.");

        RuleFor(x => x.Description)
            .NotEmpty().WithMessage("Description is required.")
            .MaximumLength(2000);
    }
}

public sealed class UpdateTimeEntryValidator : AbstractValidator<UpdateTimeEntryRequest>
{
    public UpdateTimeEntryValidator()
    {
        RuleFor(x => x.MatterId)
            .NotEmpty().WithMessage("MatterId is required.");

        RuleFor(x => x.Hours)
            .GreaterThan(0m).WithMessage("Hours must be greater than zero.")
            .LessThanOrEqualTo(24m).WithMessage("Hours cannot exceed 24 in a single entry.");

        RuleFor(x => x.Description)
            .NotEmpty().WithMessage("Description is required.")
            .MaximumLength(2000);
    }
}

public sealed class StartTimerValidator : AbstractValidator<StartTimerRequest>
{
    public StartTimerValidator()
    {
        RuleFor(x => x.MatterId)
            .NotEmpty().WithMessage("MatterId is required.");

        RuleFor(x => x.Description)
            .MaximumLength(2000);
    }
}

public sealed class StopTimerValidator : AbstractValidator<StopTimerRequest>
{
    public StopTimerValidator()
    {
        RuleFor(x => x.Description)
            .MaximumLength(2000);
    }
}
