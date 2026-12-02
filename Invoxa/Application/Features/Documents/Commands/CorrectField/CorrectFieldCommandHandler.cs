using Application.Abstractions;
using Application.Exceptions;
using Domain.Entities;
using Domain.Enums;
using Domain.Records;
using MediatR;

namespace Application.Features.Documents.Commands.CorrectField;

public sealed class CorrectFieldCommandHandler(
    IDocumentRepository documents, IAuditLogWriter audit, ICurrentUser currentUser)
    : IRequestHandler<CorrectFieldCommand>
{
    public async Task Handle(CorrectFieldCommand request, CancellationToken ct)
    {
        // Name says "extraction" but it is simply the tracked document with its reviews.
        var document = await documents.GetTrackedAsync(request.DocumentId, ct)
                       ?? throw new NotFoundException("Document", request.DocumentId);
        
        // A screen older than the stored document is refused before anything is touched.
        documents.RequireVersion(document, request.ExpectedVersion!.Value);

        var userId = currentUser.UserId;

        FieldCorrection? correction = request.Field switch
        {
            CorrectableField.DocumentNumber
                or CorrectableField.UpstreamReferenceNumber
                or CorrectableField.CheckNumber
                => document.CorrectText(request.Field, request.NewValue, userId),
            CorrectableField.IssueDate
                => document.CorrectIssueDate(
                    CorrectedValueParser.ToDate(request.NewValue), userId, request.ConfirmLargeChange),
            CorrectableField.TotalAmount
                => document.CorrectTotalAmount(
                    CorrectedValueParser.ToAmount(request.NewValue), userId, request.ConfirmLargeChange),
            CorrectableField.Currency
                => document.CorrectCurrency(
                    CorrectedValueParser.ToCurrency(request.NewValue), userId, request.ConfirmLargeChange),
            CorrectableField.Vendor
                or CorrectableField.VendorTaxId
                or CorrectableField.DocumentNumber
                or CorrectableField.UpstreamReferenceNumber
                or CorrectableField.CheckNumber
                => document.CorrectText(request.Field, request.NewValue, userId),
            _ => throw new ArgumentOutOfRangeException(nameof(request), request.Field, "Unknown field.")
        };

        // Same value as before: nothing changed, so nothing to log.
        if (correction is null) return;

        audit.Add(new AuditLog(
            userId, AuditAction.FieldCorrected, nameof(Document), document.Id,
            correction.FieldName, correction.OldValue, correction.NewValue));

        // One save: the correction and its audit row commit or fail together.
        await documents.SaveChangesAsync(ct);
    }
}