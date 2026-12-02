using Application.Abstractions;
using Application.Exceptions;
using Application.Features.Documents.Commands.CorrectField;
using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;
using NSubstitute;

namespace UnitTests.Application;

public class CorrectFieldCommandHandlerTests
{
    private const uint Version = 7;

    private readonly Guid _userId = Guid.NewGuid();
    private readonly IDocumentRepository _documents = Substitute.For<IDocumentRepository>();
    private readonly IAuditLogWriter _audit = Substitute.For<IAuditLogWriter>();
    private readonly CorrectFieldCommandHandler _sut;
    private readonly Document _doc = TestDocuments.ExtractedInvoice();

    public CorrectFieldCommandHandlerTests()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.UserId.Returns(_userId);
        _documents.GetTrackedAsync(_doc.Id, Arg.Any<CancellationToken>()).Returns(_doc);
        _sut = new CorrectFieldCommandHandler(_documents, _audit, currentUser);
    }

    [Fact]
    public async Task Correction_writes_an_audit_entry_with_old_and_new_value_and_saves()
    {
        await _sut.Handle(
            new CorrectFieldCommand(
                _doc.Id,
                CorrectableField.DocumentNumber,
                "INV-2",
                false,
                Version),
            CancellationToken.None);

        // the version the reviewer's screen was based on is what gets checked
        _documents.Received(1).RequireVersion(_doc, Version);
        _audit.Received(1).Add(Arg.Is<AuditLog>(a =>
            a.UserId == _userId && a.FieldName == "DocumentNumber"
                                && a.OldValue == "INV-1" && a.NewValue == "INV-2"));
        await _documents.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Refused_large_change_logs_and_saves_nothing()
    {
        await Assert.ThrowsAsync<ConfirmationRequiredException>(() => _sut.Handle(
            new CorrectFieldCommand(
                _doc.Id,
                CorrectableField.TotalAmount,
                "1000",
                false,
                Version),
            CancellationToken.None));

        _audit.DidNotReceive().Add(Arg.Any<AuditLog>());
        await _documents.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_screen_older_than_the_stored_document_is_refused_and_changes_nothing()
    {
        _documents.When(d => d.RequireVersion(_doc, Version))
            .Do(_ => throw new ConcurrentModificationException(new Exception("stale")));

        await Assert.ThrowsAsync<ConcurrentModificationException>(() => _sut.Handle(
            new CorrectFieldCommand(
                _doc.Id,
                CorrectableField.DocumentNumber,
                "INV-2",
                false,
                Version),
            CancellationToken.None));

        Assert.Equal("INV-1", _doc.DocumentNumber);
        _audit.DidNotReceive().Add(Arg.Any<AuditLog>());
        await _documents.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}