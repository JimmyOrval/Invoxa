using Application.Abstractions;
using MediatR;

namespace Application.Features.Audit.Queries.ListAuditTrail;

public sealed class ListAuditTrailQueryHandler(IAuditLogQueries queries)
    : IRequestHandler<ListAuditTrailQuery, IReadOnlyList<AuditEntryDto>>
{
    public Task<IReadOnlyList<AuditEntryDto>> Handle(ListAuditTrailQuery request, CancellationToken ct) =>
        queries.ListForEntityAsync(request.EntityType, request.EntityId, ct);
}