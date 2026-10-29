using Domain.Entities;
using Domain.Enums;

namespace UnitTests.Domain;

public class DiscrepancyExplanationTests
{
    private static Discrepancy Open() =>
        new(Guid.NewGuid(), Guid.NewGuid(), DiscrepancyType.AmountMismatch,
            LinkType.InvoiceToPaymentVoucher, Guid.NewGuid(), [Guid.NewGuid()], "INV-1", "fp");

    [Fact]
    public void Explaining_a_decided_discrepancy_never_touches_the_human_decision()
    {
        var d = Open();
        var user = Guid.NewGuid();
        d.Resolve("Paid the difference separately", user);

        d.RecordExplanation("The voucher is lower by 200.00 USD.", ExplanationLanguage.English);

        Assert.Equal(DiscrepancyStatus.Resolved, d.Status);
        Assert.Equal("Paid the difference separately", d.ResolutionNote);
        Assert.Equal(user, d.ResolvedByUserId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void An_empty_explanation_is_refused_and_leaves_the_row_untouched(string text)
    {
        var d = Open();

        Assert.Throws<ArgumentException>(() => d.RecordExplanation(text, ExplanationLanguage.English));

        Assert.Null(d.ExplanationText);
        Assert.Null(d.ExplainedAt);
    }

    [Fact]
    public void An_over_long_explanation_is_refused()
    {
        var d = Open();

        Assert.Throws<ArgumentException>(() =>
            d.RecordExplanation(new string('a', Discrepancy.MaxExplanationLength + 1), ExplanationLanguage.English));
    }
}