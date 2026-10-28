using Domain.Enums;

namespace Application.Features.Audit.Queries.ListAuditTrail;

public sealed record AuditEntryDto(
    Guid Id,
    Guid UserId,
    string UserName,
    AuditAction Action,
    string EntityType,
    Guid EntityId,
    string? FieldName,
    string? OldValue,
    string? NewValue,
    DateTimeOffset OccurredAt);