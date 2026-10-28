using Application.Common;
using Application.Features.Reconciliation.Commands.DismissDiscrepancy;
using Application.Features.Reconciliation.Commands.ResolveDiscrepancy;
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
    
    
    // Note is nullable on the wire so a missing value reaches the validator
    // (VALIDATION_ERROR in the error shape), the same pattern as reject.
    [HttpPost("discrepancies/{id:guid}/resolve")]
    public async Task<IActionResult> ResolveDiscrepancy(
        Guid id, [FromBody] DiscrepancyDecisionRequest request, CancellationToken ct)
    {
        await sender.Send(new ResolveDiscrepancyCommand(id, request.Note ?? string.Empty), ct);
        return NoContent();
    }

    [HttpPost("discrepancies/{id:guid}/dismiss")]
    public async Task<IActionResult> DismissDiscrepancy(
        Guid id, [FromBody] DiscrepancyDecisionRequest request, CancellationToken ct)
    {
        await sender.Send(new DismissDiscrepancyCommand(id, request.Note ?? string.Empty), ct);
        return NoContent();
    }
}

public sealed record DiscrepancyDecisionRequest(string? Note);