using Application.Abstractions;
using Application.Exceptions;
using Domain.Entities;
using Domain.Enums;
using MediatR;

namespace Application.Features.Reconciliation.Commands.ForbidLink;

public sealed class ForbidLinkCommandHandler(
    IDocumentRepository documents, ILinkDecisionRepository decisions,
    IAuditLogWriter audit, ICurrentUser currentUser, IReconciliationJobScheduler reconciliation)
    : IRequestHandler<ForbidLinkCommand>
{
    public async Task Handle(ForbidLinkCommand request, CancellationToken ct)
    {
        var upstream = await documents.GetForExtractionAsync(request.UpstreamDocumentId, ct)
                       ?? throw new NotFoundException("Document", request.UpstreamDocumentId);
        var downstream = await documents.GetForExtractionAsync(request.DownstreamDocumentId, ct)
                         ?? throw new NotFoundException("Document", request.DownstreamDocumentId);

        LinkDecision.EnsureAllowed(upstream, downstream);

        var existing = await decisions.FindPairAsync(upstream.Id, downstream.Id, ct);
        switch (existing)
        {
            case { Kind: LinkDecisionKind.Forbidden }:
                return; // the same decision again: nothing changes
            case null:
                await decisions.AddAsync(new LinkDecision(
                    Guid.NewGuid(),
                    upstream.Id,
                    downstream.Id,
                    LinkDecisionKind.Forbidden,
                    currentUser.UserId), ct);
                break;
            default:
                existing.Decide(LinkDecisionKind.Forbidden, currentUser.UserId); // replaces a Confirmed decision
                break;
        }

        audit.Add(new AuditLog(
            currentUser.UserId, AuditAction.DocumentsUnlinked, nameof(Document), downstream.Id,
            fieldName: nameof(LinkDecision.UpstreamDocumentId), oldValue: upstream.Id.ToString(), newValue: null));

        await decisions.SaveChangesAsync(ct);

        reconciliation.Enqueue();
    }
}