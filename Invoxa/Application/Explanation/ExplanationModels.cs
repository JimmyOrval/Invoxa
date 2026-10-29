using System.Globalization;
using Domain.Enums;

namespace Application.Explanation;

// One involved document, values only (no scan, no ids)
public sealed record ExplanationDocument(
    DocumentType Type,
    string? VendorName,
    string? DocumentNumber,
    DateOnly? IssueDate,
    decimal? TotalAmount,
    Currency? Currency,
    string? UpstreamReferenceNumber,
    string? CheckNumber);

// What the handler hands to the builder: the finding plus every document it involves
public sealed record ExplanationInput(
    DiscrepancyType Type,
    LinkType Link,
    string? Reference,
    IReadOnlyList<ExplanationDocument> Documents);

// A value computed by our code, so the AI never does arithmetic
public sealed record ComputedFact(string Name, string Value);

// Everything the AI is allowed to see
public sealed record DiscrepancyFacts(
    DiscrepancyType Type,
    LinkType Link,
    string? Reference,
    IReadOnlyList<ExplanationDocument> Documents,
    IReadOnlyList<ComputedFact> Computed);

internal static class ExplanationFormat
{
    public static string Amount(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    public static string Date(DateOnly value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    // "Other" is a catch-all bucket (EUR, GBP, ...): two Other amounts are not comparable.
    public static bool IsComparable(Currency? currency) => currency is Currency.USD or Currency.LBP;

    public static string CurrencyLabel(Currency? currency) => currency switch
    {
        Currency.USD => "USD",
        Currency.LBP => "LBP",
        Currency.Other => "unspecified currency",
        _ => "currency not recorded"
    };
}