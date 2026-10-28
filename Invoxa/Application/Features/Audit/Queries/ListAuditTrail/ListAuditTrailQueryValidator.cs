using FluentValidation;

namespace Application.Features.Audit.Queries.ListAuditTrail;

public sealed class ListAuditTrailQueryValidator : AbstractValidator<ListAuditTrailQuery>
{
    public ListAuditTrailQueryValidator()
    {
        RuleFor(x => x.EntityType).NotEmpty().MaximumLength(100);
        RuleFor(x => x.EntityId).NotEmpty(); // Guid.Empty fails NotEmpty
    }
}