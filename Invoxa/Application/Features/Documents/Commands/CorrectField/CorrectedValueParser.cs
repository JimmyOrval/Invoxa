using System.Globalization;
using Application.Extraction;
using Domain.Enums;

namespace Application.Features.Documents.Commands.CorrectField;

// Same rules as extraction (ISO dates, plain-number amounts, closed currency set) but strict:
// an invalid human edit is an error, never silently turned into null.
public static class CorrectedValueParser
{
    public const int MaxTextLength = 100;
    public const int MaxVendorNameLength = 200;

    // null means valid. Blank is always valid: it clears the field.
    public static string? ValidationError(CorrectableField field, string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var v = raw.Trim();

        return field switch
        {
            CorrectableField.IssueDate => TryDate(v, out _) ? null : "Date must be in yyyy-MM-dd format.",
            CorrectableField.TotalAmount => AmountError(v),
            CorrectableField.Currency => TryCurrency(v, out _) ? null : "Currency must be USD, LBP or Other.",
            CorrectableField.Vendor => v.Length > MaxVendorNameLength
                ? $"Vendor name must be at most {MaxVendorNameLength} characters." : null,
            _ => v.Length > MaxTextLength ? $"Value must be at most {MaxTextLength} characters." : null
        };
    }

    public static DateOnly? ToDate(string? raw) =>
        !string.IsNullOrWhiteSpace(raw) && TryDate(raw.Trim(), out var d) ? d : null;

    public static decimal? ToAmount(string? raw) =>
        !string.IsNullOrWhiteSpace(raw) && TryAmount(raw.Trim(), out var a) ? a : null;

    public static Currency? ToCurrency(string? raw) =>
        !string.IsNullOrWhiteSpace(raw) && TryCurrency(raw.Trim(), out var c) ? c : null;

    private static bool TryDate(string v, out DateOnly date) =>
        DateOnly.TryParseExact(v, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    private static bool TryAmount(string v, out decimal amount) =>
        decimal.TryParse(v, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture, out amount);

    private static string? AmountError(string v)
    {
        if (!TryAmount(v, out var amount)) return "Amount must be a plain number such as 1250.50.";
        if (ExtractionValueParsers.Money(amount) is null) return "Amount must be between 0 and 999,999,999,999.";
        if (decimal.Round(amount, 2) != amount) return "Amount can have at most 2 decimal places.";
        return null;
    }

    private static bool TryCurrency(string v, out Currency currency)
    {
        foreach (var name in Enum.GetNames<Currency>())
        {
            if (!name.Equals(v, StringComparison.OrdinalIgnoreCase)) continue;
            currency = Enum.Parse<Currency>(name);
            return true;
        }
        currency = default;
        return false;
    }
}