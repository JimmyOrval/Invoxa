using Application.Abstractions;
using Application.Exceptions;
using MediatR;

namespace Application.Features.Documents.Commands.RetryExtraction;

public sealed class RetryExtractionCommandHandler(
    IDocumentRepository documents, IExtractionJobScheduler scheduler)
    : IRequestHandler<RetryExtractionCommand>
{
    public async Task Handle(RetryExtractionCommand request, CancellationToken ct)
    {
        var document = await documents.GetForExtractionAsync(request.DocumentId, ct)
                       ?? throw new NotFoundException("Document", request.DocumentId);

        document.RetryExtraction();   // domain: only a Failed extraction on a Pending document
        await documents.SaveChangesAsync(ct);

        // only after the row is committed, as in upload
        scheduler.Enqueue(document.Id);
    }
}