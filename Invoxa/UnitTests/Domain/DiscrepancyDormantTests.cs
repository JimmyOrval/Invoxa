using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;

namespace UnitTests.Domain;

public class DiscrepancyDormantTests
{
    private static Discrepancy NewDiscrepancy() => new(
        Guid.NewGuid(), Guid.NewGuid(), DiscrepancyType.AmountMismatch, LinkType.InvoiceToPaymentVoucher,
        Guid.NewGuid(), [], null, "fingerprint");

    [Fact]
    public void An_open_discrepancy_cannot_be_detached_and_keeps_its_case()
    {
        var discrepancy = NewDiscrepancy();
        var caseId = discrepancy.CaseId;

        Assert.Throws<BusinessRuleException>(() => discrepancy.Detach());

        Assert.Equal(caseId, discrepancy.CaseId);
    }

    [Fact]
    public void A_decided_discrepancy_goes_dormant_and_comes_back_with_its_decision_intact()
    {
        var discrepancy = NewDiscrepancy();
        var userId = Guid.NewGuid();
        discrepancy.Dismiss("accepted by the owner", userId);

        discrepancy.Detach();
        Assert.Null(discrepancy.CaseId);

        var caseId = Guid.NewGuid();
        discrepancy.MoveToCase(caseId);

        Assert.Equal(caseId, discrepancy.CaseId);
        Assert.Equal(DiscrepancyStatus.Dismissed, discrepancy.Status);
        Assert.Equal("accepted by the owner", discrepancy.ResolutionNote);
        Assert.Equal(userId, discrepancy.ResolvedByUserId);
    }
}