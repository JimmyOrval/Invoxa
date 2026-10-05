using Application.Features.Documents.Commands.UploadDocument;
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
}