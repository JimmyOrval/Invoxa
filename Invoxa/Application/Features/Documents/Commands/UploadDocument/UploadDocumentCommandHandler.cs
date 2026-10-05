using Application.Abstractions;
using Domain.Entities;
using MediatR;

namespace Application.Features.Documents.Commands.UploadDocument;

public class UploadDocumentCommandHandler(
    IDocumentStorage storage,
    IDocumentRepository documents,
    IExtractionJobScheduler scheduler)
    : IRequestHandler<UploadDocumentCommand, UploadDocumentResult>
{
    public async Task<UploadDocumentResult> Handle(UploadDocumentCommand request, CancellationToken cancellationToken)
    {
        var documentId = Guid.NewGuid();
        var extension = Path.GetExtension(request.FileName).ToLowerInvariant();

        // store the file first: worst case on later failure is an orphaned object, not a dangling row
        var fileKey = await storage.UploadAsync(documentId, extension, request.ContentType,
            request.Content, cancellationToken);

        // persist the Pending record
        var document = new Document(documentId, request.Type, fileKey);
        await documents.AddAsync(document, cancellationToken);
        await documents.SaveChangesAsync(cancellationToken);

        // once the row is committed, hand it to the background job
        scheduler.Enqueue(document.Id);

        return new UploadDocumentResult(document.Id);
    }
}