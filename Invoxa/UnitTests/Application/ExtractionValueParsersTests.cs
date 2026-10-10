using Application.Extraction;
using Domain.Enums;

namespace UnitTests.Application;

public class ExtractionValueParsersTests
{
    [Theory]
    [InlineData("2026-09-01", true)]
    [InlineData("01/09/2026", false)]
    [InlineData("2026-13-40", false)]
    public void Only_valid_ISO_dates_survive_and_garbage_forces_review(string raw, bool valid)
    {
        var f = ExtractionValueParsers.Date(raw, 0.9, "PRINTED");
        Assert.Equal(valid, f.Value is not null);
        if (!valid) Assert.Equal(0, f.Confidence);
    }

    [Theory]
    [InlineData("USD", Currency.USD)] [InlineData("$", Currency.USD)]
    [InlineData("L.L.", Currency.LBP)] [InlineData("ل.ل", Currency.LBP)]
    [InlineData("EUR", Currency.Other)]
    public void Currencies_map_and_unknown_becomes_Other(string raw, Currency expected)
        => Assert.Equal(expected, ExtractionValueParsers.CurrencyOf(raw, 0.9, "PRINTED").Value);

    [Theory]
    [InlineData(-5)] [InlineData(1e15)]
    public void Impossible_amounts_are_nulled_with_zero_confidence(double raw)
    {
        var f = ExtractionValueParsers.Amount((decimal)raw, 0.99, "PRINTED");
        Assert.Null(f.Value);
        Assert.Equal(0, f.Confidence);
    }

    [Fact]
    public void Text_is_truncated_to_the_column_length()
        => Assert.Equal(200, ExtractionValueParsers.Text(new string('x', 500), 0.9, "PRINTED", 200).Value!.Length);

    [Theory]
    [InlineData(1.7, 1.0)] [InlineData(-3, 0.0)] [InlineData(double.NaN, 0.0)]
    public void Confidence_is_clamped(double raw, double expected)
        => Assert.Equal(expected, ExtractionValueParsers.Clamp(raw));
    
    [Theory]
    [InlineData("PRINTED", true, FieldSource.Printed)]
    [InlineData("HANDWRITTEN", true, FieldSource.Handwritten)]
    // contradiction: a value exists
    [InlineData("NOT_PRESENT", true, FieldSource.Handwritten)]
    // missing/unknown: force review
    [InlineData(null, true, FieldSource.Handwritten)]
    // a null value is always NotPresent
    [InlineData("PRINTED", false, FieldSource.NotPresent)]
    public void Source_defaults_toward_review(string? raw, bool hasValue, FieldSource expected)
        => Assert.Equal(expected, ExtractionValueParsers.SourceOf(raw, hasValue));

    [Theory]
    [InlineData("CLEAR", ImageQuality.Clear)]
    [InlineData("POOR", ImageQuality.Poor)]
    [InlineData("DEGRADED", ImageQuality.Degraded)]
    // missing/unknown never counts as Clear
    [InlineData(null, ImageQuality.Degraded)]
    [InlineData("banana", ImageQuality.Degraded)]
    public void Image_quality_unknown_never_counts_as_clear(string? raw, ImageQuality expected)
        => Assert.Equal(expected, ExtractionValueParsers.ImageQualityOf(raw));
    
    [Theory]
    [InlineData(DocumentType.Invoice, "INVOICE", true)]
    [InlineData(DocumentType.BankStatement, "BANK_RECORD", true)]
    // the case that slipped through
    [InlineData(DocumentType.BankStatement, "PAYMENT_VOUCHER", false)]
    [InlineData(DocumentType.Invoice, "OTHER", false)]
    // missing/unknown never passes
    [InlineData(DocumentType.Invoice, null, false)]
    public void Type_check_is_decided_in_code_and_unknown_never_passes(
        DocumentType selected, string? detected, bool accepted)
        => Assert.Equal(accepted, ExtractionValueParsers.TypeMismatchReason(
            selected, ExtractionValueParsers.DetectedTypeOf(detected)) is null);

    [Fact]
    public void Mismatch_reason_names_both_types()
        => Assert.Equal("This looks like a payment voucher, but it was uploaded as a bank record.",
            ExtractionValueParsers.TypeMismatchReason(
                DocumentType.BankStatement,
                DocumentType.PaymentVoucher));
}