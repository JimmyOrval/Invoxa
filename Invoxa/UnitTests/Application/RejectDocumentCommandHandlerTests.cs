using Application.Abstractions;
using Application.Features.Documents.Commands.RejectDocument;
using Domain.Entities;
using Domain.Enums;
using NSubstitute;

namespace UnitTests.Application;

public class RejectDocumentCommandHandlerTests
{
    private readonly IDocumentRepository _docs = Substitute.For<IDocumentRepository>();
    private readonly IAuditLogWriter _audit = Substitute.For<IAuditLogWriter>();
    private readonly ICurrentUser _user = Substitute.For<ICurrentUser>();
    private readonly Document _doc = TestDocuments.ExtractedInvoice();

    public RejectDocumentCommandHandlerTests()
    {
        _user.UserId.Returns(Guid.NewGuid());
        _docs.GetForExtractionAsync(_doc.Id, Arg.Any<CancellationToken>()).Returns(_doc);
    }

    [Fact]
    public async Task Reject_stores_the_trimmed_reason_and_writes_an_audit_row()
    {
        var handler = new RejectDocumentCommandHandler(_docs, _audit, _user);

        await handler.Handle(new RejectDocumentCommand(_doc.Id, "  Wrong vendor  "), default);

        Assert.Equal(DocumentStatus.Rejected, _doc.Status);
        Assert.Equal("Wrong vendor", _doc.RejectionReason);
        _audit.Received(1).Add(Arg.Is<AuditLog>(a =>
            a.Action == AuditAction.DocumentRejected && a.NewValue == "Wrong vendor"));
        await _docs.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}