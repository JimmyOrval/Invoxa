using Application.Common;
using Application.Features.Documents.Commands.UploadDocument;
using Application.Features.Documents.Queries.GetDocument;
using Application.Features.Documents.Queries.ListDocuments;
using Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Presentation.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DocumentsController(ISender sender) : ControllerBase
{
    [HttpPost]
    // slightly above the 10 MB max file rule
    [RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<IActionResult> Upload(
        IFormFile file, [FromForm] DocumentType type, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        var result = await sender.Send(
            new UploadDocumentCommand(
                stream,
                file.FileName,
                file.ContentType,
                file.Length,
                type),
            ct);

        return Accepted(new { documentId = result.DocumentId });
    }
    
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<DocumentDetailDto>> Get(Guid id, CancellationToken ct)
        => Ok(await sender.Send(new GetDocumentQuery(id), ct));

    [HttpGet]
    public async Task<ActionResult<PagedResult<DocumentListItemDto>>> List(
        [FromQuery] DocumentStatus? status, [FromQuery] DocumentType? type,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        => Ok(await sender.Send(new ListDocumentsQuery(status, type, page, pageSize), ct));
}