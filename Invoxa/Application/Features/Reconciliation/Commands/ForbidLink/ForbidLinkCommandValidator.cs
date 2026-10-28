using FluentValidation;

namespace Application.Features.Reconciliation.Commands.ForbidLink;

public sealed class ForbidLinkCommandValidator : AbstractValidator<ForbidLinkCommand>
{
    public ForbidLinkCommandValidator()
    {
        RuleFor(x => x.UpstreamDocumentId).NotEmpty();
        RuleFor(x => x.DownstreamDocumentId).NotEmpty();
    }
}