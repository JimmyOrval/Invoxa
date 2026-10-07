using Application.Extraction;
using Domain.Entities;
using Domain.Enums;

namespace Application.Abstractions;

public interface IDocumentExtractor
{
    Task<ExtractionOutcome> ExtractAsync(
        DocumentType type,
        byte[] file,
        string mimeType,
        CancellationToken ct);
}