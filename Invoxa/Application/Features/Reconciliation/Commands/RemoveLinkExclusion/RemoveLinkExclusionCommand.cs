using MediatR;

namespace Application.Features.Reconciliation.Commands.RemoveLinkExclusion;

// Undo an "unlink": the pair is no longer forbidden, so the next recompute decides about it again
// ("no opinion"). It never removes a human confirmation.
public sealed record RemoveLinkExclusionCommand(Guid UpstreamDocumentId, Guid DownstreamDocumentId) : IRequest;