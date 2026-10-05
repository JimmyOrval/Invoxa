namespace Application.Features.Documents.Commands.UploadDocument;

internal static class FileSignature
{
    private static readonly byte[] Pdf = [.. "%PDF-"u8];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF];

    public static bool MatchesKnownFormat(Stream stream)
    {
        if (!stream.CanSeek) return false;

        Span<byte> header = stackalloc byte[8];
        var start = stream.Position;
        var read = stream.Read(header);
        // leave the stream untouched for the next consumer
        stream.Position = start;

        var h = header[..read];
        return h.StartsWith(Pdf) || h.StartsWith(Png) || h.StartsWith(Jpeg);
    }
}