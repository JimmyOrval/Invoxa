namespace Application.Common;

public static class MimeTypes
{
    // The file key always ends in the extension validated at upload (pdf/png/jpg/jpeg),
    // so the extension is a reliable source for the content type.
    public static string FromFileKey(string fileKey) =>
        Path.GetExtension(fileKey).ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            _ => "application/octet-stream"
        };
}