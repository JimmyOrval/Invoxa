using MediatR;

namespace Application.Features.Reconciliation.Commands.ForbidLink;

// "Unlink": these two documents must never be linked (an existing human confirmation is replaced).
public sealed record ForbidLinkCommand(Guid UpstreamDocumentId, Guid DownstreamDocumentId) : IRequest;