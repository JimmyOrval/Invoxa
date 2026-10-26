using Application.Abstractions;
using Application.Features.Documents.Commands.VerifyDocument;
using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;
using NSubstitute;

namespace UnitTests.Application;

public class VerifyDocumentReconciliationTriggerTests
{
    private readonly IDocumentRepository _docs = Substitute.For<IDocumentRepository>();
    private readonly IVendorRepository _vendors = Substitute.For<IVendorRepository>();
    private readonly IAuditLogWriter _audit = Substitute.For<IAuditLogWriter>();
    private readonly ICurrentUser _user = Substitute.For<ICurrentUser>();
    private readonly IReconciliationJobScheduler _reconciliation = Substitute.For<IReconciliationJobScheduler>();

    public VerifyDocumentReconciliationTriggerTests()
    {
        _user.UserId.Returns(Guid.NewGuid());
        _vendors.FindAsync(Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((Vendor?)null);
    }

    private VerifyDocumentCommandHandler Handler() => new(_docs, _vendors, _audit, _user, _reconciliation);

    [Fact]
    public async Task Verify_enqueues_reconciliation_only_after_the_commit()
    {
        var doc = TestDocuments.ExtractedInvoice();
        _docs.GetForExtractionAsync(doc.Id, Arg.Any<CancellationToken>()).Returns(doc);

        await Handler().Handle(new VerifyDocumentCommand(doc.Id), CancellationToken.None);

        Received.InOrder(() =>
        {
            _docs.SaveChangesAsync(Arg.Any<CancellationToken>());
            _reconciliation.Enqueue();
        });
    }

    [Fact]
    public async Task A_refused_verify_enqueues_nothing()
    {
        // Extraction never completed, so Verify must be refused.
        var doc = new Document(Guid.NewGuid(), DocumentType.Invoice, "documents/x.pdf");
        _docs.GetForExtractionAsync(doc.Id, Arg.Any<CancellationToken>()).Returns(doc);

        await Assert.ThrowsAsync<BusinessRuleException>(
            () => Handler().Handle(new VerifyDocumentCommand(doc.Id), CancellationToken.None));

        _reconciliation.DidNotReceive().Enqueue();
    }
}