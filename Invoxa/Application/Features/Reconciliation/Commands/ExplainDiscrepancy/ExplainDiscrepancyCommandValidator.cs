using FluentValidation;

namespace Application.Features.Reconciliation.Commands.ExplainDiscrepancy;

public sealed class ExplainDiscrepancyCommandValidator : AbstractValidator<ExplainDiscrepancyCommand>
{
    public ExplainDiscrepancyCommandValidator()
    {
        RuleFor(x => x.DiscrepancyId).NotEmpty();
        RuleFor(x => x.Language).NotNull().IsInEnum();
    }
}