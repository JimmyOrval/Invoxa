using Application.Abstractions;
using Application.Exceptions;
using Domain.Entities;
using Domain.Enums;
using MediatR;

namespace Application.Features.Documents.Commands.RejectDocument;

public sealed class RejectDocumentCommandHandler(
    IDocumentRepository documents, IAuditLogWriter audit, ICurrentUser currentUser)
    : IRequestHandler<RejectDocumentCommand>
{
    public async Task Handle(RejectDocumentCommand request, CancellationToken ct)
    {
        var document = await documents.GetForExtractionAsync(request.DocumentId, ct)
                       ?? throw new NotFoundException("Document", request.DocumentId);

        var reason = request.Reason.Trim();
        document.Reject(reason);   // only a Pending document can be rejected

        audit.Add(new AuditLog(
            currentUser.UserId, AuditAction.DocumentRejected, nameof(Document), document.Id,
            fieldName: null, oldValue: null, newValue: reason));

        await documents.SaveChangesAsync(ct);
    }
}