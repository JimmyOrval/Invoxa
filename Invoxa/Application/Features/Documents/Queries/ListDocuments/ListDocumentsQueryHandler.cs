using Application.Abstractions;
using Application.Common;
using MediatR;

namespace Application.Features.Documents.Queries.ListDocuments;

public sealed class ListDocumentsHandler(IDocumentQueries queries)
    : IRequestHandler<ListDocumentsQuery, PagedResult<DocumentListItemDto>>
{
    public Task<PagedResult<DocumentListItemDto>> Handle(ListDocumentsQuery request, CancellationToken ct)
        => queries.ListAsync(request.Status, request.Type, request.Page, request.PageSize, ct);
}