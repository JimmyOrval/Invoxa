using Domain.Enums;
using Domain.Exceptions;
using Domain.Records;

namespace Domain.Entities;

public class Document
{
    public Guid Id { get; private set; }
    public DocumentType Type { get; private set; }
    public DocumentStatus Status { get; private set; }
    public string FileKey { get; private set; }
    
    // state between uploading and successful extraction
    public ExtractionStatus ExtractionStatus { get; private set; }
    
    public string? ExtractionError { get; private set; }
    
    // for the user to later know why it was rejected
    public string? RejectionReason { get; private set; }

    public Guid? VendorId { get; private set; }
    public Vendor? Vendor { get; private set; }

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
    
    public ImageQuality? ImageQuality { get; private set; }
    
    public readonly record struct FieldConfidence(
        string FieldName,
        string? AiValue,
        double Confidence,
        FieldSource Source);
    
    private readonly List<ExtractedFieldReview> _fieldReviews = [];
    public IReadOnlyCollection<ExtractedFieldReview> FieldReviews => _fieldReviews.AsReadOnly();
    
    public bool SupportsLineItems => Type is DocumentType.Invoice or DocumentType.PurchaseOrder;
    
    public Document(Guid id, DocumentType type, string fileKey)
    {
        if (string.IsNullOrWhiteSpace(fileKey))
            throw new ArgumentException("A document must have a stored file.", nameof(fileKey));

        Id = id;
        Type = type;
        FileKey = fileKey;
    }

    public void StartExtraction()
    {
        if (Status != DocumentStatus.Pending)
            throw new BusinessRuleException($"Cannot extract a {Status} document.");
        
        // Completed is the only refusal: a crashed job leaves us in Processing,
        // and the Hangfire retry must be allowed to restart it.
        if (ExtractionStatus == ExtractionStatus.Completed)
            throw new BusinessRuleException("Extraction already completed.");

        ExtractionStatus = ExtractionStatus.Processing;
        ExtractionError = null;
    }
    
    public void MarkExtractionFailed(string error)
    {
        ExtractionStatus = ExtractionStatus.Failed;
        ExtractionError = error;
    }
    
    public void ApplyExtractedFields(
        Guid? vendorId, string? documentNumber, DateOnly? issueDate,
        decimal? totalAmount, Currency? currency,
        string? upstreamReferenceNumber, string? checkNumber,
        Dictionary<string, string>? extraFields,
        IEnumerable<LineItemData>? lineItems,
        IEnumerable<FieldConfidence>? fieldConfidences = null,
        ImageQuality? imageQuality = null)
    {
        if (Status != DocumentStatus.Pending)
            throw new BusinessRuleException(
                $"Extracted fields can only be applied to a Pending document (current status: {Status}).");

        if(ExtractionStatus != ExtractionStatus.Processing)
            throw new BusinessRuleException("Extraction must be started before fields are applied.");

        VendorId = vendorId;
        DocumentNumber = documentNumber;
        IssueDate = issueDate;
        TotalAmount = totalAmount;
        Currency = currency;
        UpstreamReferenceNumber = upstreamReferenceNumber;
        CheckNumber = checkNumber;
        ExtraFields = extraFields ?? new Dictionary<string, string>();

        _lineItems.Clear();

        ImageQuality = imageQuality;

        if (SupportsLineItems)
        {
            var position = 0;
            foreach (var lineItem in lineItems ?? [])
            {
                _lineItems.Add(new LineItem(
                    Id,
                    position++,
                    lineItem.Description,
                    lineItem.Quantity,
                    lineItem.UnitPrice));
            }
        }

        _fieldReviews.Clear();
        foreach (var f in fieldConfidences ?? [])
            _fieldReviews.Add(new ExtractedFieldReview(Id, f.FieldName, f.AiValue, f.Confidence, f.Source));
        
        ExtractionStatus = ExtractionStatus.Completed;
    }

    public void Verify()
    {
        if (Status != DocumentStatus.Pending)
            throw new BusinessRuleException($"Only a Pending document can be verified (current status: {Status}).");
        if (ExtractionStatus != ExtractionStatus.Completed)
            throw new BusinessRuleException("A document can only be verified after extraction has completed.");
        Status = DocumentStatus.Verified;
    }

    public void Reject(string reason)
    {
        if(string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A rejection must have a reason.", nameof(reason));
        if (Status != DocumentStatus.Pending)
            throw new BusinessRuleException($"Only a Pending document can be rejected (current status: {Status}).");
        
        Status = DocumentStatus.Rejected;
        RejectionReason = reason;
    }

    public void Close()
    {
        if (Status != DocumentStatus.Verified)
            throw new BusinessRuleException("Only a Verified document can be closed.");
        Status = DocumentStatus.Closed;
    }
    
    // if AI says the type is not what we selected
    public void RejectFromExtraction(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A rejection needs a reason.", nameof(reason));
        if (Status != DocumentStatus.Pending || ExtractionStatus != ExtractionStatus.Processing)
            throw new BusinessRuleException("Only a document being extracted can be rejected by extraction.");

        Status = DocumentStatus.Rejected;
        RejectionReason = reason;
        // extraction did finish, its answer was "no"
        ExtractionStatus = ExtractionStatus.Completed;
    }
}