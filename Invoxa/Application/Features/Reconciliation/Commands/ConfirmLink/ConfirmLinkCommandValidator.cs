using FluentValidation;

namespace Application.Features.Reconciliation.Commands.ConfirmLink;

public sealed class ConfirmLinkCommandValidator : AbstractValidator<ConfirmLinkCommand>
{
    public ConfirmLinkCommandValidator()
    {
        RuleFor(x => x.UpstreamDocumentId).NotEmpty();
        RuleFor(x => x.DownstreamDocumentId).NotEmpty();
    }
}