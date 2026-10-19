using Application.Reconciliation;
using Domain.Enums;

namespace UnitTests;

internal static class ReconciliationTestDocuments
{
    public static readonly Guid VendorA = Guid.NewGuid();
    public static readonly Guid VendorB = Guid.NewGuid();

    // day = offset from 2026-01-01
    public static ReconciliationDocument Doc(
        DocumentType type, string? number = null, string? upstream = null, string? check = null,
        decimal amount = 1000m, Currency currency = Currency.USD, int day = 0, bool otherVendor = false) =>
        new(Guid.NewGuid(), type,
            otherVendor ? VendorB : VendorA,
            otherVendor ? "Beta Trading" : "ACME SARL",
            otherVendor ? "999" : "123456",
            number, upstream, check, amount, currency, new DateOnly(2026, 1, 1).AddDays(day));
}