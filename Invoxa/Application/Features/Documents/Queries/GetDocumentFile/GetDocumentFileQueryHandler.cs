using Application.Abstractions;
using Application.Common;
using Application.Exceptions;
using MediatR;

namespace Application.Features.Documents.Queries.GetDocumentFile;

public sealed class GetDocumentFileQueryHandler(IDocumentQueries queries, IDocumentStorage storage)
    : IRequestHandler<GetDocumentFileQuery, FileDto>
{
    public async Task<FileDto> Handle(GetDocumentFileQuery request, CancellationToken ct)
    {
        var fileKey = await queries.GetFileKeyAsync(request.Id, ct)
                      ?? throw new NotFoundException("Document",  request.Id);

        var content = await storage.DownloadAsync(fileKey, ct);
        return new FileDto(content, MimeTypes.FromFileKey(fileKey));
    }
}