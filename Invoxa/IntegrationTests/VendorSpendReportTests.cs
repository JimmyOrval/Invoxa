using Application.Abstractions;
using Application.Features.Reports.Queries.GetVendorSpend;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationTests;

// Uses the real database: needs Docker, user-secrets and applied migrations.
// Seeds its own vendors and documents and deletes them afterward; every query is
// filtered to the test's own vendor, so no other document is read into the result.
public class VendorSpendReportTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>, IDisposable
{
    private static readonly DateOnly From = new(2026, 1, 1);
    private static readonly DateOnly To = new(2026, 12, 31);

    private readonly string _tag = Guid.NewGuid().ToString("N")[..8];
    private readonly List<Guid> _documentIds = [];
    private readonly List<Guid> _vendorIds = [];
    private int _counter;

    private enum Seeded { Verified, Closed, Pending, Rejected }

    [Fact]
    public async Task Only_verified_and_closed_invoices_in_range_are_counted_per_month_and_currency()
    {
        var name = $"IT Spend {_tag}";
        var vendorId = await SeedVendor(name);

        // counted
        await SeedDocument(vendorId, name, DocumentType.Invoice, new DateOnly(2026, 1, 5), 100m, Currency.USD);
        await SeedDocument(vendorId, name, DocumentType.Invoice, new DateOnly(2026, 1, 20), 50m, Currency.USD, Seeded.Closed);
        await SeedDocument(vendorId, name, DocumentType.Invoice, new DateOnly(2026, 1, 9), 90_000_000m, Currency.LBP);
        await SeedDocument(vendorId, name, DocumentType.Invoice, new DateOnly(2026, 2, 3), 25m, Currency.USD);
        await SeedDocument(vendorId, name, DocumentType.Invoice, new DateOnly(2026, 3, 1), 70m, Currency.Other);

        // never counted
        await SeedDocument(vendorId, name, DocumentType.Invoice, new DateOnly(2026, 1, 6), 999m, Currency.USD, Seeded.Pending);
        await SeedDocument(vendorId, name, DocumentType.Invoice, new DateOnly(2026, 1, 7), 999m, Currency.USD, Seeded.Rejected);
        await SeedDocument(vendorId, name, DocumentType.PaymentVoucher, new DateOnly(2026, 1, 8), 999m, Currency.USD);
        await SeedDocument(vendorId, name, DocumentType.Invoice, new DateOnly(2025, 12, 31), 999m, Currency.USD); // before the range

        var rows = await RunAsync(vendorId);

        Assert.Equal(4, rows.Count);
        Assert.All(rows, r => Assert.Equal(name, r.VendorName));

        var janUsd = Assert.Single(rows, r =>
            r is { Month: "2026-01", Currency: Currency.USD });
        Assert.Equal(150m, janUsd.Total);
        Assert.Equal(2, janUsd.InvoiceCount);

        // another currency in the same month is its own row, never added to USD
        var janLbp = Assert.Single(rows, r =>
            r is { Month: "2026-01", Currency: Currency.LBP });
        Assert.Equal(90_000_000m, janLbp.Total);
        Assert.Equal(1, janLbp.InvoiceCount);

        var febUsd = Assert.Single(rows, r => r.Month == "2026-02");
        Assert.Equal(25m, febUsd.Total);

        // Other: counted, never summed
        var marOther = Assert.Single(rows, r => r.Month == "2026-03");
        Assert.Equal(Currency.Other, marOther.Currency);
        Assert.Null(marOther.Total);
        Assert.Equal(1, marOther.InvoiceCount);

        // months ascend
        var months = rows.Select(r => r.Month).ToList();
        Assert.Equal(months.OrderBy(m => m, StringComparer.Ordinal).ToList(), months);
    }

    [Fact]
    public async Task A_vendor_filter_limits_the_rows_and_without_it_both_vendors_appear()
    {
        var nameA = $"IT Spend A {_tag}";
        var nameB = $"IT Spend B {_tag}";
        var vendorA = await SeedVendor(nameA);
        var vendorB = await SeedVendor(nameB);
        await SeedDocument(vendorA, nameA, DocumentType.Invoice, new DateOnly(2026, 1, 5), 10m, Currency.USD);
        await SeedDocument(vendorB, nameB, DocumentType.Invoice, new DateOnly(2026, 1, 5), 20m, Currency.USD);

        var onlyA = await RunAsync(vendorA);
        Assert.Equal(vendorA, Assert.Single(onlyA).VendorId);

        // read-only: other rows of the dev database may appear too, ours must be among them
        var all = await RunAsync(null);
        Assert.Contains(all, r => r.VendorId == vendorA);
        Assert.Contains(all, r => r.VendorId == vendorB);
    }

    // helpers:

    private async Task<IReadOnlyList<VendorSpendRowDto>> RunAsync(Guid? vendorId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var handler = new GetVendorSpendQueryHandler(
            scope.ServiceProvider.GetRequiredService<IReportQueries>());
        return await handler.Handle(new GetVendorSpendQuery(From, To, vendorId), CancellationToken.None);
    }

    private async Task<Guid> SeedVendor(string name)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InvoxaDbContext>();

        var vendor = new Vendor { Name = name, TaxId = null };
        db.Vendors.Add(vendor);
        await db.SaveChangesAsync();

        _vendorIds.Add(vendor.Id);
        return vendor.Id;
    }

    private async Task SeedDocument(
        Guid vendorId, string vendorName, DocumentType type, DateOnly date, decimal amount,
        Currency currency, Seeded state = Seeded.Verified)
    {
        var doc = new Document(Guid.NewGuid(), type, "documents/it.png");
        doc.StartExtraction();
        doc.ApplyExtractedFields(
            vendorName: vendorName, vendorTaxId: null,
            documentNumber: $"IT-{_tag}-{++_counter}", issueDate: date,
            totalAmount: amount, currency: currency,
            upstreamReferenceNumber: null, checkNumber: null,
            extraFields: null, lineItems: null);

        switch (state)
        {
            case Seeded.Verified: doc.Verify(vendorId); break;
            case Seeded.Closed: doc.Verify(vendorId); doc.Close(); break;
            case Seeded.Rejected: doc.Reject("integration test"); break;
            case Seeded.Pending: break;
        }

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InvoxaDbContext>();
        db.Documents.Add(doc);
        await db.SaveChangesAsync();

        _documentIds.Add(doc.Id);
    }

    public void Dispose() => CleanupAsync().GetAwaiter().GetResult();

    // Documents first: the foreign key to vendor is Restrict.
    private async Task CleanupAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InvoxaDbContext>();

        var documentIds = _documentIds.ToList();
        var vendorIds = _vendorIds.ToList();

        await db.Documents.Where(d => documentIds.Contains(d.Id)).ExecuteDeleteAsync();
        await db.Vendors.Where(v => vendorIds.Contains(v.Id)).ExecuteDeleteAsync();
    }
}