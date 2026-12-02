using Application.Abstractions;
using Application.Exceptions;
using Domain.Entities;
using Domain.Enums;
using MediatR;

namespace Application.Features.Documents.Commands.VerifyDocument;

// Verify is the only place a master Vendor row is created or linked,
// and only from text a human has had the chance to correct
public sealed class VerifyDocumentCommandHandler(
    IDocumentRepository documents, IVendorRepository vendors,
    IAuditLogWriter audit, ICurrentUser currentUser,
    IReconciliationJobScheduler reconciliation)
    : IRequestHandler<VerifyDocumentCommand>
{
    public async Task Handle(VerifyDocumentCommand request, CancellationToken ct)
    {
        var document = await documents.GetTrackedAsync(request.DocumentId, ct)
                       ?? throw new NotFoundException("Document", request.DocumentId);
        
        // Verifying values the reviewer never saw is the dangerous case: refuse a stale screen first.
        documents.RequireVersion(document, request.ExpectedVersion!.Value);

        // Refuse before touching master data. This also guarantees VendorName is present.
        document.EnsureVerifiable();

        var name = document.VendorName!.Trim();
        var taxId = string.IsNullOrWhiteSpace(document.VendorTaxId) ? null : document.VendorTaxId.Trim();

        var vendor = await vendors.FindAsync(taxId, name, ct);
        if (vendor is null)
        {
            vendor = new Vendor { Name = name, TaxId = taxId };
            await vendors.AddAsync(vendor, ct);   // same DbContext: saved with the document
        }
        else if (vendor.TaxId is null && taxId is not null)
        {
            vendor.TaxId = taxId; // never overwrite an existing tax ID
        }

        document.Verify(vendor.Id);

        audit.Add(new AuditLog(
            currentUser.UserId, AuditAction.DocumentVerified, nameof(Document), document.Id,
            fieldName: nameof(Document.VendorId), oldValue: null, newValue: vendor.Id.ToString()));

        // One save: vendor, status change and audit row commit or fail together.
        await documents.SaveChangesAsync(ct);

        // Only after the commit, as in upload. Best effort: never throws (see the scheduler).
        reconciliation.Enqueue();
    }
}