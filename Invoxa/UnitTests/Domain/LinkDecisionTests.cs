using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;

namespace UnitTests.Domain;

public class LinkDecisionTests
{
    [Theory]
    [InlineData(DocumentType.PurchaseOrder, DocumentType.Invoice)]
    [InlineData(DocumentType.Invoice, DocumentType.PaymentVoucher)]
    [InlineData(DocumentType.PaymentVoucher, DocumentType.BankStatement)]
    public void Adjacent_documents_in_the_chain_may_be_linked(DocumentType upstream, DocumentType downstream) =>
        LinkDecision.EnsureAllowed(TestDocuments.Verified(upstream), TestDocuments.Verified(downstream));

    [Theory]
    [InlineData(DocumentType.Invoice, DocumentType.PurchaseOrder)]    // wrong direction
    [InlineData(DocumentType.PurchaseOrder, DocumentType.PaymentVoucher)] // not adjacent
    [InlineData(DocumentType.Invoice, DocumentType.BankStatement)]    // not adjacent
    public void Other_pairs_are_refused(DocumentType upstream, DocumentType downstream) =>
        Assert.Throws<BusinessRuleException>(() =>
            LinkDecision.EnsureAllowed(TestDocuments.Verified(upstream), TestDocuments.Verified(downstream)));

    [Fact]
    public void A_closed_document_can_no_longer_be_linked()
    {
        var closed = TestDocuments.Verified(DocumentType.Invoice, closed: true);
        var voucher = TestDocuments.Verified(DocumentType.PaymentVoucher);

        Assert.Throws<BusinessRuleException>(() => LinkDecision.EnsureAllowed(closed, voucher));
    }

    [Fact]
    public void A_pending_document_cannot_be_linked_yet()
    {
        var pending = TestDocuments.ExtractedInvoice(); // extracted but not verified
        var voucher = TestDocuments.Verified(DocumentType.PaymentVoucher);

        Assert.Throws<BusinessRuleException>(() => LinkDecision.EnsureAllowed(pending, voucher));
    }

    [Fact]
    public void Changing_your_mind_replaces_the_decision_instead_of_stacking_one()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var decision = new LinkDecision(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), LinkDecisionKind.Forbidden, first);

        decision.Decide(LinkDecisionKind.Confirmed, second);

        Assert.Equal(LinkDecisionKind.Confirmed, decision.Kind);
        Assert.Equal(second, decision.DecidedByUserId);
    }
}