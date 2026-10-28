using Application.Abstractions;
using Application.Features.Reconciliation.Commands.DismissDiscrepancy;
using Application.Features.Reconciliation.Commands.ResolveDiscrepancy;
using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;
using NSubstitute;

namespace UnitTests.Application;

public class DecideDiscrepancyCommandHandlerTests
{
    private readonly IDiscrepancyRepository _repository = Substitute.For<IDiscrepancyRepository>();
    private readonly IAuditLogWriter _audit = Substitute.For<IAuditLogWriter>();
    private readonly ICurrentUser _user = Substitute.For<ICurrentUser>();
    private readonly IReconciliationJobScheduler _reconciliation = Substitute.For<IReconciliationJobScheduler>();

    private readonly Discrepancy _discrepancy = new(
        Guid.NewGuid(), Guid.NewGuid(), DiscrepancyType.AmountMismatch, LinkType.InvoiceToPaymentVoucher,
        Guid.NewGuid(), [Guid.NewGuid()], null, "fingerprint");

    public DecideDiscrepancyCommandHandlerTests()
    {
        _user.UserId.Returns(Guid.NewGuid());
        _repository.GetAsync(_discrepancy.Id, Arg.Any<CancellationToken>()).Returns(_discrepancy);
    }

    private ResolveDiscrepancyCommandHandler ResolveHandler() => new(_repository, _audit, _user, _reconciliation);
    private DismissDiscrepancyCommandHandler DismissHandler() => new(_repository, _audit, _user, _reconciliation);

    [Fact]
    public async Task Resolve_stores_the_trimmed_note_and_user_audits_and_enqueues_only_after_the_commit()
    {
        await ResolveHandler().Handle(new ResolveDiscrepancyCommand(_discrepancy.Id, "  Paid in cash  "), default);

        Assert.Equal(DiscrepancyStatus.Resolved, _discrepancy.Status);
        Assert.Equal("Paid in cash", _discrepancy.ResolutionNote);
        Assert.Equal(_user.UserId, _discrepancy.ResolvedByUserId);
        _audit.Received(1).Add(Arg.Is<AuditLog>(a =>
            a.Action == AuditAction.DiscrepancyResolved
            && a.EntityType == nameof(Discrepancy)
            && a.EntityId == _discrepancy.Id
            && a.NewValue == "Paid in cash"));
        Received.InOrder(() =>
        {
            _repository.SaveChangesAsync(Arg.Any<CancellationToken>());
            _reconciliation.Enqueue();
        });
    }

    [Fact]
    public async Task Dismiss_is_its_own_outcome_with_its_own_audit_action()
    {
        await DismissHandler().Handle(new DismissDiscrepancyCommand(_discrepancy.Id, "Known bank fee"), default);

        Assert.Equal(DiscrepancyStatus.Dismissed, _discrepancy.Status);
        _audit.Received(1).Add(Arg.Is<AuditLog>(a =>
            a.Action == AuditAction.DiscrepancyDismissed && a.NewValue == "Known bank fee"));
        await _repository.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_decision_on_an_already_decided_discrepancy_is_refused_and_changes_nothing()
    {
        _discrepancy.Resolve("First decision", Guid.NewGuid());

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            DismissHandler().Handle(new DismissDiscrepancyCommand(_discrepancy.Id, "Second decision"), default));

        Assert.Equal(DiscrepancyStatus.Resolved, _discrepancy.Status);
        Assert.Equal("First decision", _discrepancy.ResolutionNote);
        _audit.DidNotReceiveWithAnyArgs().Add(null!);
        await _repository.DidNotReceiveWithAnyArgs().SaveChangesAsync(CancellationToken.None);
        _reconciliation.DidNotReceive().Enqueue();
    }
}