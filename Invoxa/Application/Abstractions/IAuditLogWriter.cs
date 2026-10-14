using Domain.Entities;

namespace Application.Abstractions;

public interface IAuditLogWriter
{
    // Stages the entry only. It is persisted by the caller's SaveChangesAsync, in the same
    // transaction as the change it describes.
    void Add(AuditLog entry);
}