using Application.Abstractions;
using Application.Features.Reconciliation.Commands.RunReconciliation;
using Application.Reconciliation;
using Domain.Enums;
using NSubstitute;
using static UnitTests.ReconciliationTestDocuments;

namespace UnitTests.Application;

public class RunReconciliationCommandHandlerTests
{
    private readonly IReconciliationRepository _repository = Substitute.For<IReconciliationRepository>();

    private RunReconciliationCommandHandler Handler() => new(_repository);

    private static ReconciliationSnapshot Snapshot(ReconciliationDocument[] docs, StoredCase[]? cases = null) =>
        new(docs, Array.Empty<DocumentPair>(), Array.Empty<DocumentPair>(),
            cases ?? Array.Empty<StoredCase>(), Array.Empty<StoredDiscrepancy>());

    private static (ReconciliationDocument Invoice, ReconciliationDocument Voucher, ReconciliationDocument Bank) Chain()
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1");
        var voucher = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", check: "CHK-1", day: 5);
        var bank = Doc(DocumentType.BankStatement, upstream: "CHK-1", day: 8);
        return (invoice, voucher, bank);
    }

    [Fact]
    public async Task A_complete_chain_is_applied_as_one_new_case_and_its_documents_are_closed()
    {
        var (invoice, voucher, bank) = Chain();
        _repository.LoadAsync(Arg.Any<CancellationToken>()).Returns(Snapshot([invoice, voucher, bank]));

        var summary = await Handler().Handle(new RunReconciliationCommand(), CancellationToken.None);

        await _repository.Received(1).ApplyAsync(
            Arg.Is<ReconciliationPlan>(p => p.Cases.Count == 1 && p.DocumentsToClose.Count == 3),
            Arg.Any<CancellationToken>());
        Assert.Equal(new ReconciliationSummary(1, 0, 0, 0, 3), summary);
    }

    [Fact]
    public async Task When_the_stored_state_is_already_up_to_date_nothing_is_applied()
    {
        var (invoice, voucher, bank) = Chain();
        var closed = new[] { invoice, voucher, bank }.Select(d => d with { IsClosed = true }).ToArray();
        var stored = new StoredCase(
            Guid.NewGuid(), null, invoice.Id, voucher.Id, bank.Id, ReconciliationStatus.FullyReconciled);
        _repository.LoadAsync(Arg.Any<CancellationToken>()).Returns(Snapshot(closed, [stored]));

        var summary = await Handler().Handle(new RunReconciliationCommand(), CancellationToken.None);

        await _repository.DidNotReceiveWithAnyArgs().ApplyAsync(null!, CancellationToken.None);
        Assert.Equal(new ReconciliationSummary(0, 0, 0, 0, 0), summary);
    }
}