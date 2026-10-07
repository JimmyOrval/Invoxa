namespace Application.Abstractions;

public interface IDocumentStorage
{
    // Stores the file and returns its object key
    Task<string> UploadAsync(
        Guid documentId,
        string extension,
        string contentType,
        Stream content, CancellationToken ct);
    
    Task<byte[]> DownloadAsync(
        string fileKey,
        CancellationToken ct);
}