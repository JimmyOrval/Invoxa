using Application.Abstractions;
using Application.Features.Documents.Commands.ReopenDocument;
using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;
using NSubstitute;

namespace UnitTests.Application;

public class ReopenDocumentCommandHandlerTests
{
    private readonly IDocumentRepository _docs = Substitute.For<IDocumentRepository>();
    private readonly IAuditLogWriter _audit = Substitute.For<IAuditLogWriter>();
    private readonly ICurrentUser _user = Substitute.For<ICurrentUser>();
    private readonly IReconciliationJobScheduler _reconciliation = Substitute.For<IReconciliationJobScheduler>();
    private readonly Guid _adminId = Guid.NewGuid();
    private readonly Document _doc = TestDocuments.ExtractedInvoice();

    public ReopenDocumentCommandHandlerTests()
    {
        _user.UserId.Returns(_adminId);
        _doc.Verify(Guid.NewGuid());
        _docs.GetTrackedAsync(_doc.Id, Arg.Any<CancellationToken>()).Returns(_doc);
    }

    private ReopenDocumentCommandHandler Handler() => new(_docs, _audit, _user, _reconciliation);

    [Fact]
    public async Task Reopening_returns_the_document_to_review_audits_the_reason_and_asks_for_a_recompute()
    {
        await Handler().Handle(
            new ReopenDocumentCommand(_doc.Id, "  verified by mistake  "), CancellationToken.None);

        Assert.Equal(DocumentStatus.Pending, _doc.Status);
        Assert.Null(_doc.VendorId);
        _audit.Received(1).Add(Arg.Is<AuditLog>(a =>
            a.Action == AuditAction.DocumentReopened && a.UserId == _adminId
            && a.EntityId == _doc.Id && a.NewValue == "verified by mistake"));
        await _docs.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        _reconciliation.Received(1).Enqueue();
    }

    [Fact]
    public async Task A_closed_document_cannot_be_reopened_and_nothing_is_saved_audited_or_enqueued()
    {
        _doc.Close();

        await Assert.ThrowsAsync<BusinessRuleException>(
            () => Handler().Handle(new ReopenDocumentCommand(_doc.Id, "too late"), CancellationToken.None));

        Assert.Equal(DocumentStatus.Closed, _doc.Status);
        _audit.DidNotReceiveWithAnyArgs().Add(null!);
        await _docs.DidNotReceiveWithAnyArgs().SaveChangesAsync(CancellationToken.None);
        _reconciliation.DidNotReceive().Enqueue();
    }
}