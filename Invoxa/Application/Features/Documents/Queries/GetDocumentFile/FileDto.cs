namespace Application.Features.Documents.Queries.GetDocumentFile;

public sealed record FileDto(byte[] Content, string ContentType);