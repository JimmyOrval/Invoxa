using FluentValidation;

namespace Application.Features.Reconciliation.Commands.ResolveDiscrepancy;

public sealed class ResolveDiscrepancyCommandValidator : AbstractValidator<ResolveDiscrepancyCommand>
{
    // Matches discrepancy.resolution_note and audit_logs.new_value (both 500).
    public const int MaxNoteLength = 500;

    public ResolveDiscrepancyCommandValidator()
    {
        RuleFor(x => x.DiscrepancyId).NotEmpty();
        RuleFor(x => x.Note).NotEmpty().MaximumLength(MaxNoteLength);
    }
}