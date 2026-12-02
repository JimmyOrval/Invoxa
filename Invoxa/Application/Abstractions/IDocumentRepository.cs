using Domain.Entities;

namespace Application.Abstractions;

public interface IDocumentRepository
{
    Task AddAsync(Document document, CancellationToken ct);
    Task SaveChangesAsync(CancellationToken ct);
    Task<Document?> GetTrackedAsync(
        Guid documentId,
        CancellationToken ct);
    
    // Refuses (ConcurrentModificationException) when the document changed after the caller read it.
    // Call right after GetTrackedAsync, before touching anything.
    void RequireVersion(Document document, uint expectedVersion);
}