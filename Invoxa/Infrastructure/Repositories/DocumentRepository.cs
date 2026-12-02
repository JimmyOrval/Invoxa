using Application.Abstractions;
using Application.Exceptions;
using Domain.Entities;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Repositories;

public class DocumentRepository(InvoxaDbContext db) : IDocumentRepository
{
    public async Task AddAsync(Document document, CancellationToken ct)
    {
        await db.Documents.AddAsync(document, ct);
    }

    public async Task SaveChangesAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrentModificationException(ex);
        }
    }

    public Task<Document?> GetTrackedAsync(
        Guid id, CancellationToken ct)
    {
        return db.Documents.Include(d
                => d.LineItems)
            .Include(d => d.FieldReviews)
            .AsSplitQuery()
            .FirstOrDefaultAsync(d => d.Id == id, ct);
    }
    
    public void RequireVersion(Document document, uint expectedVersion)
    {
        // OriginalValue is the xmin that was loaded a moment ago, i.e. the stored version right now.
        var stored = db.Entry(document).Property<uint>("xmin").OriginalValue;
        if (stored != expectedVersion)
            throw new ConcurrentModificationException(
                new DbUpdateConcurrencyException("The document changed after the caller read it."));
    }
}