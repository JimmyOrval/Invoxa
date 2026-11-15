using Application.Abstractions;
using Application.Features.Reconciliation.Commands.ConfirmLink;
using Application.Features.Reconciliation.Commands.ForbidLink;
using Application.Features.Reconciliation.Commands.RemoveLinkExclusion;
using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;
using NSubstitute;

namespace UnitTests.Application;

public class LinkDecisionCommandHandlerTests
{
    private readonly IDocumentRepository _docs = Substitute.For<IDocumentRepository>();
    private readonly ILinkDecisionRepository _decisions = Substitute.For<ILinkDecisionRepository>();
    private readonly IAuditLogWriter _audit = Substitute.For<IAuditLogWriter>();
    private readonly ICurrentUser _user = Substitute.For<ICurrentUser>();
    private readonly IReconciliationJobScheduler _reconciliation = Substitute.For<IReconciliationJobScheduler>();

    private readonly Document _invoice = TestDocuments.Verified(DocumentType.Invoice);
    private readonly Document _voucher = TestDocuments.Verified(DocumentType.PaymentVoucher);

    public LinkDecisionCommandHandlerTests()
    {
        _user.UserId.Returns(Guid.NewGuid());
        _docs.GetTrackedAsync(_invoice.Id, Arg.Any<CancellationToken>()).Returns(_invoice);
        _docs.GetTrackedAsync(_voucher.Id, Arg.Any<CancellationToken>()).Returns(_voucher);
        _decisions.FindPairAsync(Arg.Any<Guid>(), Arg.Any<Guid>(),
                Arg.Any<CancellationToken>())
            .Returns((LinkDecision?)null);
    }

    private ConfirmLinkCommandHandler ConfirmHandler() => new(_docs, _decisions, _audit, _user, _reconciliation);
    private ForbidLinkCommandHandler ForbidHandler() => new(_docs, _decisions, _audit, _user, _reconciliation);
    private RemoveLinkExclusionCommandHandler RemoveHandler() => new(_docs, _decisions, _audit, _user, _reconciliation);

    private LinkDecision Existing(LinkDecisionKind kind) =>
        new(Guid.NewGuid(), _invoice.Id, _voucher.Id, kind, Guid.NewGuid());

    private async Task AssertNothingHappened()
    {
        await _decisions.DidNotReceiveWithAnyArgs().AddAsync(null!, CancellationToken.None);
        await _decisions.DidNotReceiveWithAnyArgs().SaveChangesAsync(CancellationToken.None);
        _audit.DidNotReceiveWithAnyArgs().Add(null!);
        _reconciliation.DidNotReceive().Enqueue();
    }

    [Fact]
    public async Task
        Confirm_stores_a_confirmed_decision_audits_it_on_the_downstream_document_and_enqueues_after_the_commit()
    {
        await ConfirmHandler().Handle(new ConfirmLinkCommand(_invoice.Id, _voucher.Id), CancellationToken.None);

        await _decisions.Received(1).AddAsync(
            Arg.Is<LinkDecision>(d => d.UpstreamDocumentId == _invoice.Id
                                      && d.DownstreamDocumentId == _voucher.Id
                                      && d.Kind == LinkDecisionKind.Confirmed),
            Arg.Any<CancellationToken>());
        _audit.Received(1).Add(Arg.Is<AuditLog>(a =>
            a.Action == AuditAction.DocumentsLinked
            && a.EntityType == nameof(Document)
            && a.EntityId == _voucher.Id
            && a.NewValue == _invoice.Id.ToString()));
        Received.InOrder(() =>
        {
            _decisions.SaveChangesAsync(Arg.Any<CancellationToken>());
            _reconciliation.Enqueue();
        });
    }

    [Fact]
    public async Task Confirming_the_same_pair_again_changes_nothing()
    {
        _decisions.FindPairAsync(_invoice.Id, _voucher.Id, Arg.Any<CancellationToken>())
            .Returns(Existing(LinkDecisionKind.Confirmed));

        await ConfirmHandler().Handle(new ConfirmLinkCommand(_invoice.Id, _voucher.Id), CancellationToken.None);

        await AssertNothingHappened();
    }

    [Fact]
    public async Task A_contradicting_confirmation_is_refused_and_changes_nothing()
    {
        _decisions.HasConfirmedConflictAsync(_invoice.Id, _voucher.Id,
            Arg.Any<CancellationToken>()).Returns(true);

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            ConfirmHandler().Handle(new ConfirmLinkCommand(_invoice.Id, _voucher.Id),
                CancellationToken.None));

        await AssertNothingHappened();
    }

    [Fact]
    public async Task Confirming_a_forbidden_pair_replaces_that_decision()
    {
        var forbidden = Existing(LinkDecisionKind.Forbidden);
        _decisions.FindPairAsync(_invoice.Id, _voucher.Id, Arg.Any<CancellationToken>()).Returns(forbidden);

        await ConfirmHandler().Handle(new ConfirmLinkCommand(_invoice.Id, _voucher.Id), CancellationToken.None);

        Assert.Equal(LinkDecisionKind.Confirmed, forbidden.Kind);
        await _decisions.DidNotReceiveWithAnyArgs().AddAsync(null!, CancellationToken.None);
        await _decisions.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Forbid_stores_a_forbidden_decision_and_audits_the_unlink()
    {
        await ForbidHandler().Handle(new ForbidLinkCommand(_invoice.Id, _voucher.Id), CancellationToken.None);

        await _decisions.Received(1).AddAsync(
            Arg.Is<LinkDecision>(d => d.Kind == LinkDecisionKind.Forbidden),
            Arg.Any<CancellationToken>());
        _audit.Received(1).Add(Arg.Is<AuditLog>(a =>
            a.Action == AuditAction.DocumentsUnlinked
            && a.EntityId == _voucher.Id
            && a.OldValue == _invoice.Id.ToString()));
        Received.InOrder(() =>
        {
            _decisions.SaveChangesAsync(Arg.Any<CancellationToken>());
            _reconciliation.Enqueue();
        });
    }

    [Fact]
    public async Task A_closed_document_cannot_be_linked_or_unlinked_and_nothing_changes()
    {
        var closedInvoice = TestDocuments.Verified(DocumentType.Invoice, closed: true);
        _docs.GetTrackedAsync(closedInvoice.Id, Arg.Any<CancellationToken>()).Returns(closedInvoice);

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            ConfirmHandler().Handle(new ConfirmLinkCommand(closedInvoice.Id, _voucher.Id),
                CancellationToken.None));
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            ForbidHandler().Handle(new ForbidLinkCommand(closedInvoice.Id, _voucher.Id),
                CancellationToken.None));

        await AssertNothingHappened();
    }

        [Fact]
    public async Task Removing_an_exclusion_deletes_it_audits_it_on_the_downstream_document_and_enqueues_after_the_commit()
    {
        var forbidden = Existing(LinkDecisionKind.Forbidden);
        _decisions.FindPairAsync(_invoice.Id, _voucher.Id, Arg.Any<CancellationToken>()).Returns(forbidden);

        await RemoveHandler().Handle(
            new RemoveLinkExclusionCommand(_invoice.Id, _voucher.Id), CancellationToken.None);

        _decisions.Received(1).Remove(forbidden);
        _audit.Received(1).Add(Arg.Is<AuditLog>(a =>
            a.Action == AuditAction.LinkExclusionRemoved
            && a.EntityType == nameof(Document)
            && a.EntityId == _voucher.Id
            && a.OldValue == _invoice.Id.ToString()));
        Received.InOrder(() =>
        {
            _decisions.SaveChangesAsync(Arg.Any<CancellationToken>());
            _reconciliation.Enqueue();
        });
    }

    [Fact]
    public async Task Removing_an_exclusion_that_does_not_exist_changes_nothing()
    {
        await RemoveHandler().Handle(
            new RemoveLinkExclusionCommand(_invoice.Id, _voucher.Id), CancellationToken.None);

        _decisions.DidNotReceiveWithAnyArgs().Remove(null!);
        await AssertNothingHappened();
    }

    [Fact]
    public async Task Removing_an_exclusion_never_removes_a_confirmed_link()
    {
        _decisions.FindPairAsync(_invoice.Id, _voucher.Id, Arg.Any<CancellationToken>())
            .Returns(Existing(LinkDecisionKind.Confirmed));

        await RemoveHandler().Handle(
            new RemoveLinkExclusionCommand(_invoice.Id, _voucher.Id), CancellationToken.None);

        _decisions.DidNotReceiveWithAnyArgs().Remove(null!);
        await AssertNothingHappened();
    }

    [Fact]
    public async Task A_refused_removal_on_a_closed_document_changes_nothing()
    {
        var closedInvoice = TestDocuments.Verified(DocumentType.Invoice, closed: true);
        _docs.GetTrackedAsync(closedInvoice.Id, Arg.Any<CancellationToken>()).Returns(closedInvoice);

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            RemoveHandler().Handle(
                new RemoveLinkExclusionCommand(closedInvoice.Id, _voucher.Id), CancellationToken.None));

        _decisions.DidNotReceiveWithAnyArgs().Remove(null!);
        await AssertNothingHappened();
    }
}