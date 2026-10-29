using Application.Exceptions;
using Application.Explanation;

namespace UnitTests.Application;

public class ExplanationResponseParserTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \n ")]
    public void An_empty_answer_is_a_failure(string? raw) =>
        Assert.Throws<ExplanationUnavailableException>(() => ExplanationResponseParser.Parse(raw));

    [Fact]
    public void An_over_long_answer_is_refused_not_truncated() =>
        Assert.Throws<ExplanationUnavailableException>(
            () => ExplanationResponseParser.Parse(new string('a',
                ExplanationResponseParser.MaxLength + 1)));

    [Fact]
    public void A_valid_answer_is_returned_trimmed() =>
        Assert.Equal("The invoice is higher.",
            ExplanationResponseParser.Parse("  The invoice is higher.\n"));
}