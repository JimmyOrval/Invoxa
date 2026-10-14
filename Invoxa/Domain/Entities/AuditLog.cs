using Domain.Enums;

namespace Domain.Entities;

// General "who did what to which entity and when". EntityId is deliberately not a foreign key:
// the same table will also describe ReconciliationCase changes later.
public sealed class AuditLog
{
    private AuditLog() { }

    public AuditLog(
        Guid userId, AuditAction action, string entityType, Guid entityId,
        string? fieldName, string? oldValue, string? newValue)
    {
        Id = Guid.NewGuid();
        UserId = userId;
        Action = action;
        EntityType = entityType;
        EntityId = entityId;
        FieldName = fieldName;
        OldValue = oldValue;
        NewValue = newValue;
        OccurredAt = DateTimeOffset.UtcNow;
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public AuditAction Action { get; private set; }
    public string EntityType { get; private set; } = null!;
    public Guid EntityId { get; private set; }
    public string? FieldName { get; private set; }
    public string? OldValue { get; private set; }
    public string? NewValue { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }
}