using Application.Abstractions;
using Application.Exceptions;
using Application.Extraction;
using Application.Features.Documents.Commands.ExtractDocument;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace UnitTests.Application;

public class ExtractDocumentHandlerTests
{
    private readonly IDocumentRepository _docs = Substitute.For<IDocumentRepository>();
    private readonly IVendorRepository _vendors = Substitute.For<IVendorRepository>();
    private readonly IDocumentStorage _storage = Substitute.For<IDocumentStorage>();
    private readonly IDocumentExtractor _extractor = Substitute.For<IDocumentExtractor>();
    private readonly Document _doc = new(Guid.NewGuid(), DocumentType.Invoice, "documents/a.pdf");

    public ExtractDocumentHandlerTests()
    {
        _docs.GetForExtractionAsync(_doc.Id, Arg.Any<CancellationToken>()).Returns(_doc);
        _storage.DownloadAsync("documents/a.pdf", Arg.Any<CancellationToken>()).Returns([1, 2, 3]);
        _vendors.FindAsync(Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((Vendor?)null);
    }

    private ExtractDocumentCommandHandler Handler() =>
        new(_docs, _vendors, _storage, _extractor, NullLogger<ExtractDocumentCommandHandler>.Instance);

    private static ExtractedField<T> F<T>(T v, double c = 0.9) => new(v, c, FieldSource.Printed);

    private static ExtractedDocument Extracted() => new(
        F<string?>("ACME SARL"), 
        F<string?>(null), 
        new ExtractedField<string?>("INV-7", 0.9, FieldSource.Handwritten),
        F<DateOnly?>(new DateOnly(2026, 9, 1)), 
        F<decimal?>(120m), F<Currency?>(Currency.USD),
        F<string?>("PO-3"), F<string?>(null),
        [new ExtractedLine("Widget", 2, 60m)], 
        new Dictionary<string, string>(), ImageQuality.Degraded);

    private void ExtractorReturns(ExtractionOutcome o) =>
        _extractor.ExtractAsync(Arg.Any<DocumentType>(), Arg.Any<byte[]>(), Arg.Any<string>(),
            Arg.Any<CancellationToken>()).Returns(o);

    private void ExtractorThrows(ExtractionException ex) =>
        _extractor.ExtractAsync(Arg.Any<DocumentType>(), Arg.Any<byte[]>(), Arg.Any<string>(),
            Arg.Any<CancellationToken>()).ThrowsAsync(ex);

    [Fact]
    public async Task Successful_extraction_stores_AI_values_and_leaves_the_document_Pending()
    {
        ExtractorReturns(Extracted());
        await Handler().Handle(new ExtractDocumentCommand(_doc.Id, false), default);

        Assert.Equal(DocumentStatus.Pending, _doc.Status);          // the AI never verifies
        Assert.Equal(ExtractionStatus.Completed, _doc.ExtractionStatus);
        Assert.Equal("INV-7", _doc.DocumentNumber);
        Assert.Single(_doc.LineItems);
        Assert.Equal(8, _doc.FieldReviews.Count);
        Assert.Equal(ImageQuality.Degraded, _doc.ImageQuality);
        Assert.Equal(FieldSource.Handwritten,
            _doc.FieldReviews.Single(r => r.FieldName == "DocumentNumber").Source);
        // originals retained for Phase 2 review
        await _vendors.Received(1).AddAsync(Arg.Any<Vendor>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Wrong_document_type_is_rejected_with_the_reason_and_creates_no_vendor()
    {
        ExtractorReturns(new WrongDocumentType("This is a receipt, not an invoice."));
        await Handler().Handle(new ExtractDocumentCommand(_doc.Id, false), default);

        Assert.Equal(DocumentStatus.Rejected, _doc.Status);
        Assert.Equal("This is a receipt, not an invoice.", _doc.RejectionReason);
        await _vendors.DidNotReceive().AddAsync(Arg.Any<Vendor>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Transient_failure_rethrows_for_retry_and_stays_Processing()
    {
        ExtractorThrows(new ExtractionException("HTTP 429", isTransient: true));
        await Assert.ThrowsAsync<ExtractionException>(() => Handler().Handle(new(_doc.Id, false), default));
        Assert.Equal(ExtractionStatus.Processing, _doc.ExtractionStatus);
    }

    [Fact]
    public async Task Transient_failure_on_the_final_attempt_marks_the_document_Failed()
    {
        ExtractorThrows(new ExtractionException("HTTP 429", isTransient: true));
        await Handler().Handle(new ExtractDocumentCommand(_doc.Id, true), default);
        Assert.Equal(ExtractionStatus.Failed, _doc.ExtractionStatus);
    }

    [Fact]
    public async Task Permanent_failure_marks_Failed_immediately_without_retrying()
    {
        ExtractorThrows(new ExtractionException("HTTP 401", isTransient: false));
        await Handler().Handle(new ExtractDocumentCommand(_doc.Id, false), default);   // no exception: Hangfire must not retry
        Assert.Equal(ExtractionStatus.Failed, _doc.ExtractionStatus);
    }

    [Fact]
    public async Task Already_extracted_documents_never_call_the_AI_again()
    {
        _doc.StartExtraction();
        _doc.ApplyExtractedFields(null, "X", null, 1m, Currency.USD, null, null, null, []);

        await Handler().Handle(new ExtractDocumentCommand(_doc.Id, false), default);

        await _extractor.DidNotReceiveWithAnyArgs().ExtractAsync(default, default!, default!, default);
    }
}