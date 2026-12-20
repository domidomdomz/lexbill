using FluentValidation;

namespace LexBill.Api.Features.Leads;

public sealed class UpsertLeadValidator : AbstractValidator<UpsertLeadRequest>
{
    public UpsertLeadValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.LeadStageId)
            .NotEmpty();

        RuleFor(x => x.EstimatedValue)
            .GreaterThanOrEqualTo(0m)
            .When(x => x.EstimatedValue.HasValue);

        RuleFor(x => x.Source)
            .MaximumLength(100);

        RuleFor(x => x.Description)
            .MaximumLength(2000);
    }
}

public sealed class MoveLeadStageValidator : AbstractValidator<MoveLeadStageRequest>
{
    public MoveLeadStageValidator()
    {
        RuleFor(x => x.LeadStageId)
            .NotEmpty();
    }
}

public sealed class CreateActivityNoteValidator : AbstractValidator<CreateActivityNoteRequest>
{
    public CreateActivityNoteValidator()
    {
        RuleFor(x => x.Body)
            .NotEmpty()
            .MaximumLength(4000);
    }
}
