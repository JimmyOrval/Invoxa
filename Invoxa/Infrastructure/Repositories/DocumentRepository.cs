using Application.Abstractions;
using Domain.Entities;
using Infrastructure.Persistence;

namespace Infrastructure.Repositories;

public class DocumentRepository(InvoxaDbContext db) : IDocumentRepository
{
    public async Task AddAsync(Document document, CancellationToken ct)
    {
        await db.Documents.AddAsync(document, ct);
    }

    public async Task SaveChangesAsync(CancellationToken ct)
    {
        await db.SaveChangesAsync(ct);
    }
}