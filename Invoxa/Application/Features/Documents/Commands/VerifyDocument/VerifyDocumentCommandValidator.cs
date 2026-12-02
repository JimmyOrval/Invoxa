using FluentValidation;

namespace Application.Features.Documents.Commands.VerifyDocument;

public sealed class VerifyDocumentCommandValidator : AbstractValidator<VerifyDocumentCommand>
{
    public VerifyDocumentCommandValidator()
    {
        RuleFor(x => x.DocumentId).NotEmpty();
        RuleFor(x => x.ExpectedVersion).NotNull();
    }
}