using Application.Abstractions;
using Application.Features.Reports.Queries.GetVendorSpend;
using Domain.Enums;
using NSubstitute;

namespace UnitTests.Application;

public class GetVendorSpendQueryHandlerTests
{
    private static readonly Guid Vendor = Guid.NewGuid();

    private static async Task<IReadOnlyList<VendorSpendRowDto>> RunAsync(
        IReadOnlyList<VendorSpendAggregate> aggregates)
    {
        var queries = Substitute.For<IReportQueries>();
        queries.GetVendorSpendAsync(
                Arg.Any<DateOnly>(), Arg.Any<DateOnly>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(aggregates);

        return await new GetVendorSpendQueryHandler(queries).Handle(
            new GetVendorSpendQuery(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), null),
            CancellationToken.None);
    }

    [Fact]
    public async Task Other_currency_keeps_its_count_but_never_gets_a_total()
    {
        // even if the data layer hands over a number, it must not reach the API
        IReadOnlyList<VendorSpendAggregate> rows =
        [
            new(Vendor, "Acme", 2026, 3, Currency.Other, 70m, 2),
            new(Vendor, "Acme", 2026, 3, Currency.USD, 100m, 1)
        ];

        var result = await RunAsync(rows);

        var other = Assert.Single(result, r => r.Currency == Currency.Other);
        Assert.Null(other.Total);
        Assert.Equal(2, other.InvoiceCount);

        var usd = Assert.Single(result, r => r.Currency == Currency.USD);
        Assert.Equal(100m, usd.Total);
    }

    [Fact]
    public async Task Months_are_zero_padded_and_rows_are_ordered_by_month_then_vendor_name()
    {
        IReadOnlyList<VendorSpendAggregate> rows =
        [
            new(Vendor, "Beta", 2026, 11, Currency.USD, 1m, 1),
            new(Vendor, "Zeta", 2026, 2, Currency.USD, 1m, 1),
            new(Vendor, "alpha", 2026, 2, Currency.USD, 1m, 1)
        ];

        var result = await RunAsync(rows);

        Assert.Equal(["2026-02", "2026-02", "2026-11"], result.Select(r => r.Month));
        Assert.Equal(["alpha", "Zeta", "Beta"], result.Select(r => r.VendorName));
    }
}