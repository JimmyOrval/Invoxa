using Application.Abstractions;
using MediatR;

namespace Application.Features.Vendors.Queries.ListVendors;

public sealed class ListVendorsQueryHandler(IVendorQueries queries)
    : IRequestHandler<ListVendorsQuery, IReadOnlyList<VendorListItemDto>>
{
    public Task<IReadOnlyList<VendorListItemDto>> Handle(ListVendorsQuery request, CancellationToken ct)
        => queries.ListAsync(ct);
}