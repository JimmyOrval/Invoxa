using FluentValidation;

namespace Application.Features.Reports.Queries.GetVendorSpend;

public sealed class GetVendorSpendQueryValidator : AbstractValidator<GetVendorSpendQuery>
{
    public const int MaxRangeYears = 5;

    public GetVendorSpendQueryValidator()
    {
        RuleFor(x => x.From).NotNull().WithMessage("'from' is required (yyyy-MM-dd).");
        RuleFor(x => x.To).NotNull().WithMessage("'to' is required (yyyy-MM-dd).");

        RuleFor(x => x.To)
            .Must((q, to) => to!.Value >= q.From!.Value)
            .When(q => q.From.HasValue && q.To.HasValue)
            .WithMessage("'to' must not be before 'from'.");

        RuleFor(x => x.To)
            .Must((q, to) => to!.Value <= q.From!.Value.AddYears(MaxRangeYears))
            .When(q => q.From.HasValue && q.To.HasValue && q.To >= q.From)
            .WithMessage($"The range must not exceed {MaxRangeYears} years.");

        RuleFor(x => x.VendorId)
            .NotEqual(Guid.Empty)
            .When(x => x.VendorId.HasValue);
    }
}