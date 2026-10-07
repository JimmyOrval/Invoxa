using System.Globalization;
using Domain.Enums;

namespace Application.Extraction;

public class ExtractionValueParsers
{
    public static double Clamp(double? c) => c is { } v && !double.IsNaN(v) ? Math.Clamp(v, 0, 1) : 0;

    public static ExtractedField<string?> Text(string? raw, double? conf, int maxLength)
    {
        var v = string.IsNullOrWhiteSpace(raw) ? null : raw.Trim();
        if (v is { } s && s.Length > maxLength) v = s[..maxLength];
        return new ExtractedField<string?>(v, Clamp(conf));
    }

    // ISO only: the prompt demands YYYY-MM-DD. Anything else means the model ignored us, so force review.
    public static ExtractedField<DateOnly?> Date(string? raw, double? conf)
    {
        if (string.IsNullOrWhiteSpace(raw)) return new ExtractedField<DateOnly?>(null, Clamp(conf));
        return DateOnly.TryParseExact(raw.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var d)
            ? new ExtractedField<DateOnly?>(d, Clamp(conf))
            : new ExtractedField<DateOnly?>(null, 0);
    }

    public static decimal? Money(decimal? v) => v is >= 0 and < 1_000_000_000_000m ? v : null;

    public static ExtractedField<decimal?> Amount(decimal? raw, double? conf)
        => Money(raw) is { } ok ? new ExtractedField<decimal?>(ok, Clamp(conf))
            : new ExtractedField<decimal?>(null, raw is null ? Clamp(conf) : 0);

    public static ExtractedField<Currency?> CurrencyOf(string? raw, double? conf)
    {
        var key = new string((raw ?? "").Where(c => !char.IsWhiteSpace(c) && c != '.').ToArray())
            .ToUpperInvariant();
        if (key.Length == 0) return new ExtractedField<Currency?>(null, Clamp(conf));

        var parsed = key switch
        {
            "USD" or "$" or "US$" => Currency.USD,
            "LBP" or "LL" or "لل" => Currency.LBP,
            _ => Currency.Other          // EUR etc.: kept, and routed through review
        };
        return new ExtractedField<Currency?>(parsed, Clamp(conf));
    }
}