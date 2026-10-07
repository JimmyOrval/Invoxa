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
        var f = ExtractionValueParsers.Date(raw, 0.9);
        Assert.Equal(valid, f.Value is not null);
        if (!valid) Assert.Equal(0, f.Confidence);
    }

    [Theory]
    [InlineData("USD", Currency.USD)] [InlineData("$", Currency.USD)]
    [InlineData("L.L.", Currency.LBP)] [InlineData("ل.ل", Currency.LBP)]
    [InlineData("EUR", Currency.Other)]
    public void Currencies_map_and_unknown_becomes_Other(string raw, Currency expected)
        => Assert.Equal(expected, ExtractionValueParsers.CurrencyOf(raw, 0.9).Value);

    [Theory]
    [InlineData(-5)] [InlineData(1e15)]
    public void Impossible_amounts_are_nulled_with_zero_confidence(double raw)
    {
        var f = ExtractionValueParsers.Amount((decimal)raw, 0.99);
        Assert.Null(f.Value);
        Assert.Equal(0, f.Confidence);
    }

    [Fact]
    public void Text_is_truncated_to_the_column_length()
        => Assert.Equal(200, ExtractionValueParsers.Text(new string('x', 500), 0.9, 200).Value!.Length);

    [Theory]
    [InlineData(1.7, 1.0)] [InlineData(-3, 0.0)] [InlineData(double.NaN, 0.0)]
    public void Confidence_is_clamped(double raw, double expected)
        => Assert.Equal(expected, ExtractionValueParsers.Clamp(raw));
}