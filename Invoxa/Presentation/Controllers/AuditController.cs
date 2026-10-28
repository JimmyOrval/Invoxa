using Application.Features.Audit.Queries.ListAuditTrail;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Presentation.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuditController(ISender sender) : ControllerBase
{
    // Read-only history of one entity: ?entityType=Document&entityId=<id>. Both parameters are nullable on the
    // wire so a missing value reaches the validator (VALIDATION_ERROR in the error shape), as with reject.
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AuditEntryDto>>> List(
        [FromQuery] string? entityType, [FromQuery] Guid? entityId, CancellationToken ct)
        => Ok(await sender.Send(new ListAuditTrailQuery(entityType ?? string.Empty, entityId ?? Guid.Empty), ct));
}