using Application.Features.Vendors.Queries.ListVendors;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Presentation.Controllers;

[ApiController]
[Route("api/[controller]")]
public class VendorsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<VendorListItemDto>>> List(CancellationToken ct)
        => Ok(await sender.Send(new ListVendorsQuery(), ct));
}