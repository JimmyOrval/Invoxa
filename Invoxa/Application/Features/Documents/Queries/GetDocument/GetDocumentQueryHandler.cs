using Application.Abstractions;
using Application.Exceptions;
using Domain.Entities;
using MediatR;

namespace Application.Features.Documents.Queries.GetDocument;

public sealed class GetDocumentHandler(IDocumentQueries queries)
    : IRequestHandler<GetDocumentQuery, DocumentDetailDto>
{
    public async Task<DocumentDetailDto> Handle(GetDocumentQuery request, CancellationToken ct)
    {
        return await queries.GetByIdAsync(request.Id, ct)
               ?? throw new NotFoundException("Document",  request.Id);
    }
}