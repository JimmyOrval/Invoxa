using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;

namespace UnitTests.Domain;

public class DiscrepancyTests
{
    private static Discrepancy NewOpen() =>
        new(Guid.NewGuid(), Guid.NewGuid(), DiscrepancyType.AmountMismatch, LinkType.InvoiceToPaymentVoucher,
            Guid.NewGuid(), [Guid.NewGuid()], null, "fingerprint");

    [Fact]
    public void Resolving_records_the_trimmed_note_the_user_and_the_time()
    {
        var discrepancy = NewOpen();
        var user = Guid.NewGuid();

        discrepancy.Resolve("  Difference paid in cash.  ", user);

        Assert.Equal(DiscrepancyStatus.Resolved, discrepancy.Status);
        Assert.Equal("Difference paid in cash.", discrepancy.ResolutionNote);
        Assert.Equal(user, discrepancy.ResolvedByUserId);
        Assert.NotNull(discrepancy.ResolvedAt);
    }

    [Fact]
    public void Dismissing_is_its_own_outcome()
    {
        var discrepancy = NewOpen();

        discrepancy.Dismiss("Known bank fee.", Guid.NewGuid());

        Assert.Equal(DiscrepancyStatus.Dismissed, discrepancy.Status);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_decision_without_a_note_is_refused_and_changes_nothing(string? note)
    {
        var discrepancy = NewOpen();

        Assert.Throws<ArgumentException>(() => discrepancy.Resolve(note!, Guid.NewGuid()));

        Assert.Equal(DiscrepancyStatus.Open, discrepancy.Status);
        Assert.Null(discrepancy.ResolvedByUserId);
        Assert.Null(discrepancy.ResolvedAt);
    }

    [Fact]
    public void A_decided_discrepancy_cannot_be_decided_again_and_keeps_its_first_decision()
    {
        var discrepancy = NewOpen();
        var firstUser = Guid.NewGuid();
        discrepancy.Resolve("First decision.", firstUser);

        Assert.Throws<BusinessRuleException>(() => discrepancy.Dismiss("Second decision.", Guid.NewGuid()));

        Assert.Equal(DiscrepancyStatus.Resolved, discrepancy.Status);
        Assert.Equal("First decision.", discrepancy.ResolutionNote);
        Assert.Equal(firstUser, discrepancy.ResolvedByUserId);
    }
}