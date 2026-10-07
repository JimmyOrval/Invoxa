using Domain.Entities;

namespace Application.Abstractions;

public interface IDocumentRepository
{
    Task AddAsync(Document document, CancellationToken ct);
    Task SaveChangesAsync(CancellationToken ct);
    Task<Document?> GetForExtractionAsync(
        Guid documentId,
        CancellationToken ct);
}