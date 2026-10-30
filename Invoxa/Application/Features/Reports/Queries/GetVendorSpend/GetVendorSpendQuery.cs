using MediatR;

namespace Application.Features.Reports.Queries.GetVendorSpend;

// From and To are nullable on the wire so a missing value reaches the validator
// (VALIDATION_ERROR in our error shape). The validator guarantees both exist.
public sealed record GetVendorSpendQuery(
    DateOnly? From,
    DateOnly? To,
    Guid? VendorId) : IRequest<IReadOnlyList<VendorSpendRowDto>>;