using FluentValidation;

namespace Application.Features.Reconciliation.Commands.DismissDiscrepancy;

public sealed class DismissDiscrepancyCommandValidator : AbstractValidator<DismissDiscrepancyCommand>
{
    // Matches discrepancy.resolution_note and audit_logs.new_value (both 500).
    public const int MaxNoteLength = 500;

    public DismissDiscrepancyCommandValidator()
    {
        RuleFor(x => x.DiscrepancyId).NotEmpty();
        RuleFor(x => x.Note).NotEmpty().MaximumLength(MaxNoteLength);
    }
}