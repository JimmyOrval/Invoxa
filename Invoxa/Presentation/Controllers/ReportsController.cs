using Application.Features.Reports.Queries.GetVendorSpend;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Presentation.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ReportsController(ISender sender) : ControllerBase
{
    // Nullable parameters so a missing from/to reaches the validator (our error shape).
    [HttpGet("vendor-spend")]
    public async Task<ActionResult<IReadOnlyList<VendorSpendRowDto>>> VendorSpend(
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] Guid? vendorId,
        CancellationToken ct)
        => Ok(await sender.Send(new GetVendorSpendQuery(from, to, vendorId), ct));
}