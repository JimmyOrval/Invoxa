using Application.Features.Reconciliation.Commands.RunReconciliation;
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
}