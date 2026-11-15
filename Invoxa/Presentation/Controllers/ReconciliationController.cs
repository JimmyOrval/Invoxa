using Application.Common;
using Application.Features.Reconciliation.Commands.ConfirmLink;
using Application.Features.Reconciliation.Commands.DismissDiscrepancy;
using Application.Features.Reconciliation.Commands.ExplainDiscrepancy;
using Application.Features.Reconciliation.Commands.ForbidLink;
using Application.Features.Reconciliation.Commands.ResolveDiscrepancy;
using Application.Features.Reconciliation.Commands.RemoveLinkExclusion;
using Application.Features.Reconciliation.Commands.RunReconciliation;
using Application.Features.Reconciliation.Queries.GetCandidates;
using Application.Features.Reconciliation.Queries.GetCase;
using Application.Features.Reconciliation.Queries.GetExclusions;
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
    
    
    // What could this document be linked to (upstream) or have linked to it (downstream)? Best first.
    [HttpGet("documents/{id:guid}/candidates")]
    public async Task<ActionResult<CandidatesDto>> GetCandidates(Guid id, CancellationToken ct)
        => Ok(await sender.Send(new GetCandidatesQuery(id), ct));

    // A person links two documents (replaces an automatic link). Ids are nullable on the wire so a missing
    // value reaches the validator (VALIDATION_ERROR in our error shape).
    [HttpPost("links")]
    public async Task<IActionResult> ConfirmLink([FromBody] LinkRequest request, CancellationToken ct)
    {
        await sender.Send(new ConfirmLinkCommand(
            request.UpstreamDocumentId ?? Guid.Empty, request.DownstreamDocumentId ?? Guid.Empty), ct);
        return NoContent();
    }

    // "Unlink": these two documents must never be linked.
    [HttpPost("unlinks")]
    public async Task<IActionResult> ForbidLink([FromBody] LinkRequest request, CancellationToken ct)
    {
        await sender.Send(new ForbidLinkCommand(
            request.UpstreamDocumentId ?? Guid.Empty, request.DownstreamDocumentId ?? Guid.Empty), ct);
        return NoContent();
    }

        // Undo an "unlink": the pair is no longer forbidden and the next recompute decides about it again.
    [HttpPost("unexclude")]
    public async Task<IActionResult> RemoveLinkExclusion([FromBody] LinkRequest request, CancellationToken ct)
    {
        await sender.Send(new RemoveLinkExclusionCommand(
            request.UpstreamDocumentId ?? Guid.Empty, request.DownstreamDocumentId ?? Guid.Empty), ct);
        return NoContent();
    }

    // Pairs excluded for this document (hidden from the candidate list). A plain array, newest first.
    [HttpGet("documents/{id:guid}/exclusions")]
    public async Task<ActionResult<IReadOnlyList<ExclusionDto>>> GetExclusions(Guid id, CancellationToken ct)
        => Ok(await sender.Send(new GetExclusionsQuery(id), ct));
    
    // On-demand AI wording of the facts (what differs, never why). Both roles, any discrepancy status.
    [HttpPost("discrepancies/{id:guid}/explain")]
    public async Task<ActionResult<ExplanationDto>> ExplainDiscrepancy(
        Guid id, [FromBody] ExplainRequest request, CancellationToken ct)
        => Ok(await sender.Send(new ExplainDiscrepancyCommand(id, request.Language), ct));
}

public sealed record DiscrepancyDecisionRequest(string? Note);

public sealed record LinkRequest(Guid? UpstreamDocumentId, Guid? DownstreamDocumentId);

public sealed record ExplainRequest(ExplanationLanguage? Language);