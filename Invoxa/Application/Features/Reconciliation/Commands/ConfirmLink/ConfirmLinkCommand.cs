using MediatR;

namespace Application.Features.Reconciliation.Commands.ConfirmLink;

public sealed record ConfirmLinkCommand(Guid UpstreamDocumentId, Guid DownstreamDocumentId) : IRequest;