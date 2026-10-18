using Application.Abstractions;
using Application.Features.Documents.Commands.RetryExtraction;
using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;
using NSubstitute;

namespace UnitTests.Application;

public class RetryExtractionCommandHandlerTests
{
    private readonly IDocumentRepository _docs = Substitute.For<IDocumentRepository>();
    private readonly IExtractionJobScheduler _scheduler = Substitute.For<IExtractionJobScheduler>();
    private readonly Document _doc = new(Guid.NewGuid(), DocumentType.Invoice, "documents/a.pdf");

    public RetryExtractionCommandHandlerTests()
    {
        _docs.GetForExtractionAsync(_doc.Id, Arg.Any<CancellationToken>()).Returns(_doc);
    }

    private RetryExtractionCommandHandler Handler() => new(_docs, _scheduler);

    [Fact]
    public async Task Retry_requeues_the_document_and_enqueues_the_job_only_after_the_commit()
    {
        _doc.StartExtraction();
        _doc.MarkExtractionFailed("HTTP 503");

        await Handler().Handle(new RetryExtractionCommand(_doc.Id), CancellationToken.None);

        Assert.Equal(ExtractionStatus.Queued, _doc.ExtractionStatus);
        Received.InOrder(() =>
        {
            _docs.SaveChangesAsync(Arg.Any<CancellationToken>());
            _scheduler.Enqueue(_doc.Id);
        });
    }

    [Fact]
    public async Task A_refused_retry_saves_and_enqueues_nothing()
    {
        // Queued, not Failed: retry must be refused
        await Assert.ThrowsAsync<BusinessRuleException>(
            () => Handler().Handle(new RetryExtractionCommand(_doc.Id), CancellationToken.None));

        await _docs.DidNotReceiveWithAnyArgs().SaveChangesAsync(CancellationToken.None);
        _scheduler.DidNotReceiveWithAnyArgs().Enqueue(Guid.Empty);
    }
}