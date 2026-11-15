using FluentValidation;

namespace Application.Features.Reconciliation.Commands.RemoveLinkExclusion;

public sealed class RemoveLinkExclusionCommandValidator : AbstractValidator<RemoveLinkExclusionCommand>
{
    public RemoveLinkExclusionCommandValidator()
    {
        RuleFor(x => x.UpstreamDocumentId).NotEmpty();
        RuleFor(x => x.DownstreamDocumentId).NotEmpty();
    }
}