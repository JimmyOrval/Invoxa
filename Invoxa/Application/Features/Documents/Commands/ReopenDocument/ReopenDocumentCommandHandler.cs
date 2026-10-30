using Application.Abstractions;
using Application.Exceptions;
using Domain.Entities;
using Domain.Enums;
using MediatR;

namespace Application.Features.Documents.Commands.ReopenDocument;

public sealed class ReopenDocumentCommandHandler(
    IDocumentRepository documents, IAuditLogWriter audit, ICurrentUser currentUser,
    IReconciliationJobScheduler reconciliation)
    : IRequestHandler<ReopenDocumentCommand>
{
    public async Task Handle(ReopenDocumentCommand request, CancellationToken ct)
    {
        var document = await documents.GetTrackedAsync(request.DocumentId, ct)
                       ?? throw new NotFoundException("Document", request.DocumentId);

        var reason = request.Reason.Trim();
        document.Reopen();   // refuses anything but a Verified document, before anything changes

        audit.Add(new AuditLog(
            currentUser.UserId, AuditAction.DocumentReopened, nameof(Document), document.Id,
            fieldName: null, oldValue: null, newValue: reason));

        // One save: the status change and its audit row commit or fail together. A stale writer (for example
        // reconciliation closing this document at the same moment) is refused by xmin: 409, nothing changes.
        await documents.SaveChangesAsync(ct);

        // Only after the commit. Best effort: never throws. The document leaves reconciliation on the next run.
        reconciliation.Enqueue();
    }
}