using FluentValidation;

namespace Application.Features.Documents.Commands.ReopenDocument;

public sealed class ReopenDocumentCommandValidator : AbstractValidator<ReopenDocumentCommand>
{
    // The reason is stored in audit_logs.new_value (500 characters).
    public const int MaxReasonLength = 500;

    public ReopenDocumentCommandValidator()
    {
        RuleFor(x => x.DocumentId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(MaxReasonLength);
    }
}