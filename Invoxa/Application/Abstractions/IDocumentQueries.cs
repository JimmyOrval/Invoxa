using Application.Common;
using Application.Features.Documents.Queries.GetDocument;
using Application.Features.Documents.Queries.ListDocuments;
using Domain.Enums;

namespace Application.Abstractions;

public interface IDocumentQueries
{
    Task<DocumentDetailDto?> GetByIdAsync(Guid id, CancellationToken ct);
 
    Task<PagedResult<DocumentListItemDto>> ListAsync(
        DocumentStatus? status,
        DocumentType? type,
        int page,
        int pageSize,
        CancellationToken ct);
    
    Task<string?> GetFileKeyAsync(Guid id, CancellationToken ct);
    
    Task<bool> HasPossibleDuplicateAsync(Guid id, CancellationToken ct);
}