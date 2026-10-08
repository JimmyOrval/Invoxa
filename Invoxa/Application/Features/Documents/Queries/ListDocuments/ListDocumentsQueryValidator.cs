using FluentValidation;

namespace Application.Features.Documents.Queries.ListDocuments;

public sealed class ListDocumentsValidator : AbstractValidator<ListDocumentsQuery>
{
    public const int MaxPageSize = 100;
 
    public ListDocumentsValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, MaxPageSize);
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Type).IsInEnum();
    }
}