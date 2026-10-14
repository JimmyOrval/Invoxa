using Application.Abstractions;
using Domain.Entities;
using Infrastructure.Persistence;

namespace Infrastructure.Repositories;

// Shares the scoped DbContext with DocumentRepository on purpose: the audit row is saved by
// the same SaveChangesAsync as the change it describes (one transaction).
internal sealed class AuditLogWriter(InvoxaDbContext db) : IAuditLogWriter
{
    public void Add(AuditLog entry) => db.Set<AuditLog>().Add(entry);
}