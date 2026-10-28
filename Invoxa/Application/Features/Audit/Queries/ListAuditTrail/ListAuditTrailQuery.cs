using MediatR;

namespace Application.Features.Audit.Queries.ListAuditTrail;

public sealed record ListAuditTrailQuery(string EntityType, Guid EntityId)
    : IRequest<IReadOnlyList<AuditEntryDto>>;