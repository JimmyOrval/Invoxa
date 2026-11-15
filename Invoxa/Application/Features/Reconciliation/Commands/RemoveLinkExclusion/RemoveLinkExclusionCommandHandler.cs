using Application.Abstractions;
using Application.Exceptions;
using Domain.Entities;
using Domain.Enums;
using MediatR;

namespace Application.Features.Reconciliation.Commands.RemoveLinkExclusion;

public sealed class RemoveLinkExclusionCommandHandler(
    IDocumentRepository documents, ILinkDecisionRepository decisions,
    IAuditLogWriter audit, ICurrentUser currentUser, IReconciliationJobScheduler reconciliation)
    : IRequestHandler<RemoveLinkExclusionCommand>
{
    public async Task Handle(RemoveLinkExclusionCommand request, CancellationToken ct)
    {
        var upstream = await documents.GetTrackedAsync(request.UpstreamDocumentId, ct)
                       ?? throw new NotFoundException("Document", request.UpstreamDocumentId);
        var downstream = await documents.GetTrackedAsync(request.DownstreamDocumentId, ct)
                         ?? throw new NotFoundException("Document", request.DownstreamDocumentId);

        // Same guard as confirm and forbid, before anything changes: Closed stays final.
        LinkDecision.EnsureAllowed(upstream, downstream);

        var existing = await decisions.FindPairAsync(upstream.Id, downstream.Id, ct);
        if (existing is not { Kind: LinkDecisionKind.Forbidden })
            return; // nothing to undo (a Confirmed link is undone with Unlink, not here)

        decisions.Remove(existing);

        audit.Add(new AuditLog(
            currentUser.UserId, AuditAction.LinkExclusionRemoved, nameof(Document), downstream.Id,
            fieldName: nameof(LinkDecision.UpstreamDocumentId), oldValue: upstream.Id.ToString(), newValue: null));

        await decisions.SaveChangesAsync(ct);

        // The pair may now match automatically; best effort, never throws.
        reconciliation.Enqueue();
    }
}