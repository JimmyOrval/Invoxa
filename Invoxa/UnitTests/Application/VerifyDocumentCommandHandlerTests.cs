using Application.Abstractions;
using Application.Exceptions;
using Application.Features.Documents.Commands.VerifyDocument;
using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;
using NSubstitute;

namespace UnitTests.Application;

public class VerifyDocumentCommandHandlerTests
{
    private const uint Version = 7;

    private readonly IDocumentRepository _docs = Substitute.For<IDocumentRepository>();
    private readonly IVendorRepository _vendors = Substitute.For<IVendorRepository>();
    private readonly IAuditLogWriter _audit = Substitute.For<IAuditLogWriter>();
    private readonly ICurrentUser _user = Substitute.For<ICurrentUser>();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Document _doc = TestDocuments.ExtractedInvoice();

    public VerifyDocumentCommandHandlerTests()
    {
        _user.UserId.Returns(_userId);
        _docs.GetTrackedAsync(_doc.Id, Arg.Any<CancellationToken>()).Returns(_doc);
        _vendors.FindAsync(Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((Vendor?)null);
    }

    private VerifyDocumentCommandHandler Handler() => new(
        _docs,
        _vendors,
        _audit,
        _user,
        Substitute.For<IReconciliationJobScheduler>());

    [Fact]
    public async Task Verify_creates_the_vendor_from_the_confirmed_text_links_it_and_audits()
    {
        await Handler().Handle(new VerifyDocumentCommand(_doc.Id, Version), CancellationToken.None);

        _docs.Received(1).RequireVersion(_doc, Version);
        Assert.Equal(DocumentStatus.Verified, _doc.Status);
        await _vendors.Received(1).AddAsync(
            Arg.Is<Vendor>(v => v.Name == "ACME SARL" && v.TaxId == "123456" && v.Id == _doc.VendorId),
            Arg.Any<CancellationToken>());
        _audit.Received(1).Add(Arg.Is<AuditLog>(a =>
            a.Action == AuditAction.DocumentVerified && a.UserId == _userId && a.EntityId == _doc.Id));
        await _docs.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_refused_verify_touches_no_master_data_and_saves_nothing()
    {
        // a human clears a required field, so Verify must be refused
        _doc.CorrectText(CorrectableField.DocumentNumber, null, _userId);

        await Assert.ThrowsAsync<BusinessRuleException>(
            () => Handler().Handle(new VerifyDocumentCommand(_doc.Id, Version), CancellationToken.None));

        Assert.Equal(DocumentStatus.Pending, _doc.Status);
        await _vendors.DidNotReceiveWithAnyArgs().FindAsync(null, null!, CancellationToken.None);
        await _vendors.DidNotReceiveWithAnyArgs().AddAsync(null!, CancellationToken.None);
        _audit.DidNotReceiveWithAnyArgs().Add(null!);
        await _docs.DidNotReceiveWithAnyArgs().SaveChangesAsync(CancellationToken.None);
    }

    [Fact]
    public async Task A_screen_older_than_the_stored_document_is_refused_before_any_master_data_is_touched()
    {
        _docs.When(d => d.RequireVersion(_doc, Version))
            .Do(_ => throw new ConcurrentModificationException(new Exception("stale")));

        await Assert.ThrowsAsync<ConcurrentModificationException>(
            () => Handler().Handle(new VerifyDocumentCommand(_doc.Id, Version), CancellationToken.None));

        Assert.Equal(DocumentStatus.Pending, _doc.Status);
        await _vendors.DidNotReceiveWithAnyArgs().FindAsync(null, null!, CancellationToken.None);
        await _vendors.DidNotReceiveWithAnyArgs().AddAsync(null!, CancellationToken.None);
        _audit.DidNotReceiveWithAnyArgs().Add(null!);
        await _docs.DidNotReceiveWithAnyArgs().SaveChangesAsync(CancellationToken.None);
    }
}