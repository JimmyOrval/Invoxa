using FluentValidation;

namespace Application.Features.Documents.Commands.CorrectField;

public sealed class CorrectFieldCommandValidator : AbstractValidator<CorrectFieldCommand>
{
    public CorrectFieldCommandValidator()
    {
        RuleFor(x => x.DocumentId).NotEmpty();
        RuleFor(x => x.Field).IsInEnum();
        RuleFor(x => x.ExpectedVersion).NotNull();
        RuleFor(x => x).Custom((command, context) =>
        {
            var error = CorrectedValueParser.ValidationError(command.Field, command.NewValue);
            if (error is not null) context.AddFailure(nameof(command.NewValue), error);
        });
    }
}