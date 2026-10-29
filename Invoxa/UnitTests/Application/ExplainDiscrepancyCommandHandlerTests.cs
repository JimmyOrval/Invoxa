using Application.Abstractions;
using Application.Exceptions;
using Application.Explanation;
using Application.Features.Reconciliation.Commands.ExplainDiscrepancy;
using Domain.Entities;
using Domain.Enums;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace UnitTests.Application;

public class ExplainDiscrepancyCommandHandlerTests
{
    private readonly IDiscrepancyRepository _discrepancies = Substitute.For<IDiscrepancyRepository>();
    private readonly IReconciliationQueries _queries = Substitute.For<IReconciliationQueries>();
    private readonly IDiscrepancyExplainer _explainer = Substitute.For<IDiscrepancyExplainer>();
    private readonly ExplainDiscrepancyCommandHandler _handler;

    public ExplainDiscrepancyCommandHandlerTests()
    {
        _handler = new ExplainDiscrepancyCommandHandler(_discrepancies, _queries, _explainer);

        IReadOnlyList<ExplanationDocument> documents =
        [
            new(DocumentType.Invoice, "Acme", "INV-1", new DateOnly(2026, 10, 1), 1200m, Currency.USD, null, null),
            new(DocumentType.PaymentVoucher, "Acme", "PV-1", new DateOnly(2026, 10, 5), 1000m, Currency.USD, "INV-1", "CHK-9")
        ];
        _queries.GetDocumentsForExplanationAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(documents);
        _explainer.ExplainAsync(Arg.Any<DiscrepancyFacts>(), Arg.Any<ExplanationLanguage>(), Arg.Any<CancellationToken>())
            .Returns("The voucher is lower than the invoice by 200.00 USD.");
    }

    private Discrepancy Existing()
    {
        var d = new Discrepancy(Guid.NewGuid(), Guid.NewGuid(), DiscrepancyType.AmountMismatch,
            LinkType.InvoiceToPaymentVoucher, Guid.NewGuid(), [Guid.NewGuid()], "INV-1", "fp");
        _discrepancies.GetAsync(d.Id, Arg.Any<CancellationToken>()).Returns(d);
        return d;
    }

    private static ExplainDiscrepancyCommand Ask(Guid id, ExplanationLanguage language) => new(id, language);

    [Fact]
    public async Task A_stored_explanation_in_the_same_language_is_returned_without_asking_the_AI_again()
    {
        var d = Existing();

        var first = await _handler.Handle(Ask(d.Id, ExplanationLanguage.English), default);
        var second = await _handler.Handle(Ask(d.Id, ExplanationLanguage.English), default);

        Assert.Equal(first, second);
        await _explainer.Received(1).ExplainAsync(
            Arg.Any<DiscrepancyFacts>(), Arg.Any<ExplanationLanguage>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Another_language_asks_the_AI_again_and_replaces_the_stored_text()
    {
        var d = Existing();
        await _handler.Handle(Ask(d.Id, ExplanationLanguage.English), default);

        var arabic = await _handler.Handle(Ask(d.Id, ExplanationLanguage.Arabic), default);

        Assert.Equal(ExplanationLanguage.Arabic, arabic.Language);
        Assert.Equal(ExplanationLanguage.Arabic, d.ExplanationLanguage);
        await _explainer.Received(2).ExplainAsync(
            Arg.Any<DiscrepancyFacts>(), Arg.Any<ExplanationLanguage>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_AI_failure_changes_nothing_and_saves_nothing()
    {
        var d = Existing();
        _explainer.ExplainAsync(Arg.Any<DiscrepancyFacts>(), Arg.Any<ExplanationLanguage>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new ExplanationUnavailableException("down"));

        await Assert.ThrowsAsync<ExplanationUnavailableException>(
            () => _handler.Handle(Ask(d.Id, ExplanationLanguage.English), default));

        Assert.Null(d.ExplanationText);
        await _discrepancies.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Losing_a_race_on_save_still_returns_the_text_and_never_throws()
    {
        var d = Existing();
        _discrepancies.SaveChangesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new ConcurrentModificationException(new Exception("race")));

        var result = await _handler.Handle(Ask(d.Id, ExplanationLanguage.English), default);

        Assert.Equal("The voucher is lower than the invoice by 200.00 USD.", result.Text);
    }

    [Fact]
    public async Task An_unknown_discrepancy_is_not_found_and_the_AI_is_never_called()
    {
        _discrepancies.GetAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((Discrepancy?)null);

        await Assert.ThrowsAsync<NotFoundException>(
            () => _handler.Handle(Ask(Guid.NewGuid(), ExplanationLanguage.English), default));

        await _explainer.DidNotReceiveWithAnyArgs().ExplainAsync(default!, default, default);
    }
}