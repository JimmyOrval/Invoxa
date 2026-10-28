using FluentValidation;

namespace Application.Features.Reconciliation.Queries.ListCases;

public sealed class ListCasesQueryValidator : AbstractValidator<ListCasesQuery>
{
    public const int MaxPageSize = 100;

    public ListCasesQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, MaxPageSize);
        RuleFor(x => x.Status).IsInEnum();
    }
}