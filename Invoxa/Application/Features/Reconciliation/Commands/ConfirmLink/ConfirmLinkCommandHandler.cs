using Application.Abstractions;
using Application.Exceptions;
using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;
using MediatR;

namespace Application.Features.Reconciliation.Commands.ConfirmLink;

public sealed class ConfirmLinkCommandHandler(
    IDocumentRepository documents, ILinkDecisionRepository decisions,
    IAuditLogWriter audit, ICurrentUser currentUser, IReconciliationJobScheduler reconciliation)
    : IRequestHandler<ConfirmLinkCommand>
{
    public async Task Handle(ConfirmLinkCommand request, CancellationToken ct)
    {
        var upstream = await documents.GetForExtractionAsync(request.UpstreamDocumentId, ct)
                       ?? throw new NotFoundException("Document", request.UpstreamDocumentId);
        var downstream = await documents.GetForExtractionAsync(request.DownstreamDocumentId, ct)
                         ?? throw new NotFoundException("Document", request.DownstreamDocumentId);

        // Adjacent types, both Verified. Refuses before anything is staged.
        LinkDecision.EnsureAllowed(upstream, downstream);

        var existing = await decisions.FindPairAsync(upstream.Id, downstream.Id, ct);
        if (existing is { Kind: LinkDecisionKind.Confirmed })
            return; // the same decision again: nothing changes, so no audit row and no job

        // A document has at most one human-confirmed partner on each side.
        if (await decisions.HasConfirmedConflictAsync(upstream.Id, downstream.Id, ct))
            throw new BusinessRuleException(
                "One of these documents is already linked by a person to a different document. Unlink that pair first.");

        if (existing is null)
            await decisions.AddAsync(new LinkDecision(
                Guid.NewGuid(), upstream.Id, downstream.Id, LinkDecisionKind.Confirmed, currentUser.UserId), ct);
        else
            existing.Decide(LinkDecisionKind.Confirmed, currentUser.UserId); // replaces a Forbidden decision

        audit.Add(new AuditLog(
            currentUser.UserId, AuditAction.DocumentsLinked, nameof(Document), downstream.Id,
            fieldName: nameof(LinkDecision.UpstreamDocumentId), oldValue: null, newValue: upstream.Id.ToString()));

        // One save: the decision and its audit row commit or fail together.
        await decisions.SaveChangesAsync(ct);

        // Only after the commit; best effort (see the scheduler).
        reconciliation.Enqueue();
    }
}