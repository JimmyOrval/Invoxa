using FluentValidation;

namespace Application.Features.Documents.Commands.UploadDocument;

public class UploadDocumentCommandValidator : AbstractValidator<UploadDocumentCommand>
{
    public const long MaxBytes = 10 * 1024 * 1024;

    private static readonly HashSet<string> AllowedExtensions =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".pdf", ".jpg", ".jpeg", ".png" };

    public UploadDocumentCommandValidator()
    {
        RuleFor(x => x.Type).IsInEnum();

        RuleFor(x => x.Length)
            .GreaterThan(0).WithMessage("The file is empty.")
            .LessThanOrEqualTo(MaxBytes).WithMessage("The file exceeds the 10 MB limit.");

        RuleFor(x => x.FileName)
            .NotEmpty()
            .Must(name => AllowedExtensions.Contains(Path.GetExtension(name)))
            .WithMessage("Only PDF, JPG and PNG files are accepted.");
        
        RuleFor(x => x.Content)
            .Must(FileSignature.MatchesKnownFormat)
            .WithMessage("The file content does not match a supported format.");
    }
}