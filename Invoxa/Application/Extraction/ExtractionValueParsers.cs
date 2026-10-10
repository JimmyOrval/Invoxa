using System.Globalization;
using Domain.Enums;

namespace Application.Extraction;

public class ExtractionValueParsers
{
    public static double Clamp(double? c) => c is { } v && !double.IsNaN(v) ? Math.Clamp(v, 0, 1) : 0;

    public static ExtractedField<string?> Text(string? raw, double? conf, string? source, int maxLength)
    {
        var v = Clean(raw, maxLength);
        return new ExtractedField<string?>(v, Clamp(conf), SourceOf(source, v is not null));
    }

    public static ExtractedField<DateOnly?> Date(string? raw, double? conf, string? source)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return new ExtractedField<DateOnly?>(null, Clamp(conf), FieldSource.NotPresent);
        return DateOnly.TryParseExact(raw.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var d)
            ? new ExtractedField<DateOnly?>(d, Clamp(conf), SourceOf(source, true))
            : new ExtractedField<DateOnly?>(null, 0, FieldSource.NotPresent); // unparseable: null + confidence 0 forces review
    }

    public static ExtractedField<decimal?> Amount(decimal? raw, double? conf, string? source)
        => Money(raw) is { } ok
            ? new ExtractedField<decimal?>(ok, Clamp(conf), SourceOf(source, true))
            : new ExtractedField<decimal?>(null, raw is null ? Clamp(conf) : 0, FieldSource.NotPresent);

    public static ExtractedField<Currency?> CurrencyOf(string? raw, double? conf, string? source)
    {
        var key = new string((raw ?? "").Where(c => !char.IsWhiteSpace(c) && c != '.').ToArray())
            .ToUpperInvariant();
        if (key.Length == 0) return new ExtractedField<Currency?>(null, Clamp(conf), FieldSource.NotPresent);

        var parsed = key switch
        {
            "USD" or "$" or "US$" => Currency.USD,
            "LBP" or "LL" or "لل" => Currency.LBP,
            _ => Currency.Other
        };
        return new ExtractedField<Currency?>(parsed, Clamp(conf), SourceOf(source, true));
    }
    
    public static decimal? Money(decimal? v) => v is >= 0 and < 1_000_000_000_000m ? v : null;

    public static string? Clean(string? raw, int maxLength)
    {
        var v = string.IsNullOrWhiteSpace(raw) ? null : raw.Trim();
        return v is { Length: > 0 } s && s.Length > maxLength ? s[..maxLength] : v;
    }

    // null value => NotPresent. Unknown/missing source, or NOT_PRESENT on a non-null value
    // (the model contradicting itself) => Handwritten, which forces review.
    public static FieldSource SourceOf(string? raw, bool hasValue)
    {
        if (!hasValue) return FieldSource.NotPresent;
        return raw?.Trim().ToUpperInvariant() switch
        {
            "PRINTED" => FieldSource.Printed,
            _ => FieldSource.Handwritten
        };
    }

    // CLEAR and POOR are taken at face value; DEGRADED, unknown and missing all land on Degraded,
    // which flags every field for review.
    public static ImageQuality ImageQualityOf(string? raw) => raw?.Trim().ToUpperInvariant() switch
    {
        "CLEAR" => ImageQuality.Clear,
        "POOR" => ImageQuality.Poor,
        _ => ImageQuality.Degraded
    };
    
    public static DocumentType? DetectedTypeOf(string? raw) => raw?.Trim().ToUpperInvariant() switch
    {
        "INVOICE" => DocumentType.Invoice,
        "PURCHASE_ORDER" => DocumentType.PurchaseOrder,
        "PAYMENT_VOUCHER" => DocumentType.PaymentVoucher,
        "BANK_RECORD" => DocumentType.BankStatement,
        // OTHER, missing or unknown never passes
        _ => null
    };

    private static string Label(DocumentType t) => t switch
    {
        DocumentType.Invoice => "invoice",
        DocumentType.PurchaseOrder => "purchase order",
        DocumentType.PaymentVoucher => "payment voucher",
        _ => "bank record"
    };

    // null means the detected type agrees with the selected one
    public static string? TypeMismatchReason(DocumentType selected, DocumentType? detected) =>
        detected == selected ? null
        : detected is { } d ? $"This looks like a {Label(d)}, but it was uploaded as a {Label(selected)}."
        : "This does not look like an invoice, purchase order, payment voucher or bank record.";
}