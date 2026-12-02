using Application.Common;
using Application.Features.Documents.Commands.CorrectField;
using Application.Features.Documents.Commands.RejectDocument;
using Application.Features.Documents.Commands.ReopenDocument;
using Application.Features.Documents.Commands.RetryExtraction;
using Application.Features.Documents.Commands.UploadDocument;
using Application.Features.Documents.Commands.VerifyDocument;
using Application.Features.Documents.Queries.GetDocument;
using Application.Features.Documents.Queries.GetDocumentFile;
using Application.Features.Documents.Queries.ListDocuments;
using Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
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
    
    [HttpGet("{id:guid}/file")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetFile(Guid id, CancellationToken ct)
    {
        var file = await sender.Send(new GetDocumentFileQuery(id), ct);

        Response.Headers.CacheControl = "private, max-age=3600";
        Response.Headers.XContentTypeOptions = "nosniff";

        // No file name passed on purpose: the response is "inline", so the browser
        // (and later the React review screen) renders the scan instead of downloading it.
        return File(file.Content, file.ContentType);
    }
    
    [HttpPut("{id:guid}/fields/{field}")]
    public async Task<IActionResult> CorrectField(
        Guid id, CorrectableField field, [FromBody] CorrectFieldRequest request, CancellationToken ct)
    {
        await sender.Send(
            new CorrectFieldCommand(id, field, request.Value, request.ConfirmLargeChange, request.ExpectedVersion), ct);
        return NoContent();
    }
    
    [HttpPost("{id:guid}/verify")]
    public async Task<IActionResult> Verify(
        Guid id, [FromBody] VerifyDocumentRequest request, CancellationToken ct)
    {
        // ExpectedVersion is nullable on the wire so a missing value reaches the validator.
        await sender.Send(new VerifyDocumentCommand(id, request.ExpectedVersion), ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/reject")]
    public async Task<IActionResult> Reject(
        Guid id, [FromBody] RejectDocumentRequest request, CancellationToken ct)
    {
        // Reason is nullable on the wire so a missing value reaches the validator
        // (VALIDATION_ERROR in the error shape) instead of ASP.NET's own 400.
        await sender.Send(new RejectDocumentCommand(id, request.Reason ?? string.Empty), ct);
        return NoContent();
    }
    
    [HttpPost("{id:guid}/retry-extraction")]
    [Authorize(Roles = nameof(UserRole.Admin))]
    public async Task<IActionResult> RetryExtraction(Guid id, CancellationToken ct)
    {
        await sender.Send(new RetryExtractionCommand(id), ct);
        return Accepted();
    }
    
        [HttpPost("{id:guid}/reopen")]
        [Authorize(Roles = nameof(UserRole.Admin))]
        public async Task<IActionResult> Reopen(
            Guid id, [FromBody] ReopenDocumentRequest request, CancellationToken ct)
        {
            // Same wire pattern as reject: a missing reason reaches the validator (VALIDATION_ERROR).
            await sender.Send(new ReopenDocumentCommand(id, request.Reason ?? string.Empty), ct);
            return NoContent();
        }
}

public sealed record CorrectFieldRequest(string? Value, bool ConfirmLargeChange = false, uint? ExpectedVersion = null);

public sealed record VerifyDocumentRequest(uint? ExpectedVersion);

public sealed record RejectDocumentRequest(string? Reason);

public sealed record ReopenDocumentRequest(string? Reason);