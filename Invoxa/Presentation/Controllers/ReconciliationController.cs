using Application.Common;
using Application.Features.Reconciliation.Commands.RunReconciliation;
using Application.Features.Reconciliation.Queries.GetCase;
using Application.Features.Reconciliation.Queries.ListCases;
using Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Presentation.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ReconciliationController(ISender sender) : ControllerBase
{
    // Recovery and demo tool: recompute links, cases and discrepancies now. Safe to repeat:
    // when nothing changed, the summary is all zeros.
    [HttpPost("run")]
    [Authorize(Roles = nameof(UserRole.Admin))]
    public async Task<IActionResult> Run(CancellationToken ct) =>
        Ok(await sender.Send(new RunReconciliationCommand(), ct));
    
    [HttpGet("cases")]
    public async Task<ActionResult<PagedResult<CaseListItemDto>>> ListCases(
        [FromQuery] ReconciliationStatus? status, [FromQuery] Guid? documentId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        => Ok(await sender.Send(new ListCasesQuery(status, documentId, page, pageSize), ct));

    [HttpGet("cases/{id:guid}")]
    public async Task<ActionResult<CaseDetailDto>> GetCase(Guid id, CancellationToken ct)
        => Ok(await sender.Send(new GetCaseQuery(id), ct));
}