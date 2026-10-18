using FluentValidation;

namespace Application.Features.Documents.Commands.RejectDocument;

public sealed class RejectDocumentCommandValidator : AbstractValidator<RejectDocumentCommand>
{
    // Matches the document.rejection_reason column
    public const int MaxReasonLength = 500;

    public RejectDocumentCommandValidator()
    {
        RuleFor(x => x.DocumentId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(MaxReasonLength);
    }
}