using Domain.Enums;

namespace Domain.Entities;

public class Document
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public DocumentType Type { get; private set; }
    public DocumentStatus Status { get; private set; } = DocumentStatus.Pending;
    public string FileUrl { get; private set; }

    public Guid? VendorId { get; private set; }
    public virtual Vendor? Vendor { get; private set; }

    // example: PO# or Invoice#...
    public string? DocumentNumber { get; private set; }
    public DateOnly? IssueDate { get; private set; }
    public decimal? TotalAmount { get; private set; }
    public Currency? Currency { get; private set; }
    
    // Invoice references PO through this number...
    public string? UpstreamReferenceNumber { get; private set; }
    
    // this exists for vouchers and bank statements
    // (voucher might need both this and UpstreamRef#)
    public string? CheckNumber { get; private set; }
    
    // if anything else was extracted that doesn't
    // match any of the above fields, it sits here
    public Dictionary<string, string> ExtraFields { get; private set; } = new();

    public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;

    // references all individual items on PO or Invoice
    private readonly List<LineItem> _lineItems = [];
    public IReadOnlyCollection<LineItem> LineItems => _lineItems.AsReadOnly();
    
    public Document(DocumentType type, string fileUrl)
    {
        if (string.IsNullOrWhiteSpace(fileUrl))
            throw new ArgumentException("A document must have a stored file.", nameof(fileUrl));

        Type = type;
        FileUrl = fileUrl;
        Status = DocumentStatus.Pending;
    }

    public void ApplyExtractedFields(
        Guid? vendorId, string? documentNumber, DateOnly? issueDate,
        decimal? totalAmount, Currency? currency,
        string? upstreamReferenceNumber, string? checkNumber,
        Dictionary<string, string>? extraFields)
    {
        if (Status != DocumentStatus.Pending)
            throw new InvalidOperationException(
                $"Extracted fields can only be applied to a Pending document (current status: {Status}).");

        VendorId = vendorId;
        DocumentNumber = documentNumber;
        IssueDate = issueDate;
        TotalAmount = totalAmount;
        Currency = currency;
        UpstreamReferenceNumber = upstreamReferenceNumber;
        CheckNumber = checkNumber;
        ExtraFields = extraFields ?? new Dictionary<string, string>();
    }

    public void AddLineItem(string description, decimal quantity, decimal unitPrice)
        => _lineItems.Add(new LineItem(Id, description, quantity, unitPrice)
        {
            DocumentId = Id
        });

    public void Verify()
    {
        if (Status != DocumentStatus.Pending)
            throw new InvalidOperationException($"Only a Pending document can be verified (current status: {Status}).");
        Status = DocumentStatus.Verified;
    }

    public void Reject()
    {
        if (Status != DocumentStatus.Pending)
            throw new InvalidOperationException($"Only a Pending document can be rejected (current status: {Status}).");
        Status = DocumentStatus.Rejected;
    }

    public void Close()
    {
        if (Status != DocumentStatus.Verified)
            throw new InvalidOperationException("Only a Verified document can be closed.");
        Status = DocumentStatus.Closed;
    }
}