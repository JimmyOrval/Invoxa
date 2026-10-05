using Application.Features.Documents.Commands.UploadDocument;
using Domain.Enums;

namespace UnitTests.Application;

public class UploadDocumentValidatorTests
{
    private static readonly byte[] Pdf = [.. "%PDF-1.7 test"u8];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0];
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0];
    private static readonly byte[] Text = [.. "just some text"u8];

    private static bool IsValid(byte[] bytes, string name, long? length = null, Stream? stream = null)
    {
        var cmd = new UploadDocumentCommand(stream ?? new MemoryStream(bytes), name,
            "application/octet-stream", length ?? bytes.Length, DocumentType.Invoice);
        return new UploadDocumentCommandValidator().Validate(cmd).IsValid;
    }

    [Theory]
    [InlineData("a.pdf")] [InlineData("a.PNG")] [InlineData("a.jpg")]
    public void Real_files_are_accepted(string name)
    {
        var bytes = name.EndsWith("pdf", StringComparison.OrdinalIgnoreCase) ? Pdf
                  : name.EndsWith("png", StringComparison.OrdinalIgnoreCase) ? Png : Jpeg;
        Assert.True(IsValid(bytes, name));
    }

    [Theory]
    [InlineData("a.pdf")] [InlineData("a.png")] [InlineData("a.jpg")]
    public void Text_renamed_to_an_allowed_extension_is_rejected(string name)
        => Assert.False(IsValid(Text, name));

    [Fact] public void Disallowed_extension_is_rejected() => Assert.False(IsValid(Pdf, "a.txt"));
    [Fact] public void Empty_file_is_rejected() => Assert.False(IsValid([], "a.pdf"));

    [Fact]
    public void Oversized_file_is_rejected()
        => Assert.False(IsValid(Pdf, "a.pdf", UploadDocumentCommandValidator.MaxBytes + 1));

    [Fact]
    public void Validation_leaves_the_stream_at_position_zero()
    {
        // otherwise MinIO would silently upload a file missing its first bytes
        var stream = new MemoryStream(Pdf);
        IsValid(Pdf, "a.pdf", stream: stream);
        Assert.Equal(0, stream.Position);
    }

    [Fact]
    public void Non_seekable_stream_is_rejected()
        => Assert.False(IsValid(Pdf, "a.pdf", stream: new NonSeekable(Pdf)));

    private sealed class NonSeekable(byte[] b) : MemoryStream(b) { public override bool CanSeek => false; }
}