using System.Globalization;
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
    // Vendor as extracted, then human-corrected. The shared Vendor row is linked
    // only at Verify, so AI misreads never reach master data.
    public string? VendorName { get; private set; }
    public string? VendorTaxId { get; private set; }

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
    
    // Admin action for a document whose extraction ended in Failed. Puts it back in the queue;
    // the caller enqueues the job only after this change is committed.
    public void RetryExtraction()
    {
        if (Status != DocumentStatus.Pending)
            throw new BusinessRuleException($"Only a Pending document can be retried (current status: {Status}).");
        if (ExtractionStatus != ExtractionStatus.Failed)
            throw new BusinessRuleException("Only a document whose extraction failed can be retried.");

        ExtractionStatus = ExtractionStatus.Queued;
        ExtractionError = null;
    }
    
    public void ApplyExtractedFields(
        string? vendorName, string? vendorTaxId, string? documentNumber,
        DateOnly? issueDate, decimal? totalAmount, Currency? currency,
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

        VendorName = vendorName;
        VendorTaxId = vendorTaxId;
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

    // Every precondition for Verify, callable on its own so the handler can refuse
    // before it resolves (and possibly creates) a vendor.
    public void EnsureVerifiable()
    {
        if (Status != DocumentStatus.Pending)
            throw new BusinessRuleException($"Only a Pending document can be verified (current status: {Status}).");
        if (ExtractionStatus != ExtractionStatus.Completed)
            throw new BusinessRuleException("A document can only be verified after extraction has completed.");

        var missing = MissingRequiredFields();
        if (missing.Count > 0)
            throw new BusinessRuleException(
                $"Cannot verify: required fields are missing ({string.Join(", ", missing)}).");
    }

    public void Verify(Guid vendorId)
    {
        if (vendorId == Guid.Empty)
            throw new ArgumentException("A verified document must be linked to a vendor.", nameof(vendorId));
        EnsureVerifiable();

        VendorId = vendorId;
        Status = DocumentStatus.Verified;
    }
    
    // Single source of truth for "required": used by Verify() as a hard gate and by
    // ReviewFlagEvaluator to flag the same fields during review.
    public static IReadOnlyList<string> MissingRequiredFields(
        DocumentType type, string? vendorName, string? documentNumber,
        DateOnly? issueDate, decimal? totalAmount, Currency? currency)
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(vendorName)) missing.Add("Vendor");
        if (type is DocumentType.Invoice or DocumentType.PurchaseOrder
            && string.IsNullOrWhiteSpace(documentNumber))
            missing.Add("DocumentNumber");
        if (issueDate is null) missing.Add("IssueDate");
        if (totalAmount is null) missing.Add("TotalAmount");
        if (currency is null) missing.Add("Currency");
        return missing;
    }

    public IReadOnlyList<string> MissingRequiredFields() =>
        MissingRequiredFields(Type, VendorName, DocumentNumber, IssueDate, TotalAmount, Currency);
    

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
    
        // Admin correction for a document that was verified by mistake. Only a Verified document can go back
        // to review: a Closed one is final (its whole chain was reconciled) and only reconciliation closes documents.
        // The vendor link is cleared so "VendorId is set only at Verify" keeps holding; the Vendor row itself stays.
        // Extraction status and field reviews are untouched, so the document is correctable again.
        public void Reopen()
        {
            if (Status == DocumentStatus.Closed)
                throw new BusinessRuleException("A Closed document is final and cannot be reopened.");
            if (Status != DocumentStatus.Verified)
                throw new BusinessRuleException($"Only a Verified document can be reopened (current status: {Status}).");
    
            Status = DocumentStatus.Pending;
            VendorId = null;
            Vendor = null;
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
    
    // Human Correction

    // Thresholds for "large" edits. They exist to catch digit slips (x10, /10), not ordinary fixes.
    private const decimal LargeAmountChangeRatio = 0.5m;
    private const int LargeDateChangeDays = 31;

    public FieldCorrection? CorrectText(CorrectableField field, string? value, Guid correctedByUserId)
    {
        EnsureCorrectable();
        EnsureFieldApplies(field);
        var review = ReviewFor(field);

        var normalized = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        var current = field switch
        {
            CorrectableField.Vendor => VendorName,
            CorrectableField.VendorTaxId => VendorTaxId,
            CorrectableField.DocumentNumber => DocumentNumber,
            CorrectableField.UpstreamReferenceNumber => UpstreamReferenceNumber,
            CorrectableField.CheckNumber => CheckNumber,
            _ => throw new ArgumentException($"{field} is not a text field.", nameof(field))
        };
        if (current == normalized) return null;

        switch (field)
        {
            case CorrectableField.Vendor: VendorName = normalized; break;
            case CorrectableField.VendorTaxId: VendorTaxId = normalized; break;
            case CorrectableField.DocumentNumber: DocumentNumber = normalized; break;
            case CorrectableField.UpstreamReferenceNumber: UpstreamReferenceNumber = normalized; break;
            default: CheckNumber = normalized; break;
        }

        return Record(review, field, current, normalized, correctedByUserId);
    }

    public FieldCorrection? CorrectIssueDate(DateOnly? value, Guid correctedByUserId, bool confirmLargeChange)
    {
        EnsureCorrectable();
        var review = ReviewFor(CorrectableField.IssueDate);

        var current = IssueDate;
        if (current == value) return null;

        if (!confirmLargeChange && current is { } before && value is { } after
            && Math.Abs(after.DayNumber - before.DayNumber) > LargeDateChangeDays)
            throw new ConfirmationRequiredException(
                $"Moving the issue date from {FormatDate(before)} to {FormatDate(after)} is a large change and needs confirmation.");

        IssueDate = value;
        return Record(review, CorrectableField.IssueDate, FormatDate(current), FormatDate(value), correctedByUserId);
    }

    public FieldCorrection? CorrectTotalAmount(decimal? value, Guid correctedByUserId, bool confirmLargeChange)
    {
        EnsureCorrectable();
        var review = ReviewFor(CorrectableField.TotalAmount);

        var current = TotalAmount;
        if (current == value) return null;

        if (!confirmLargeChange && current is { } before && value is { } after && before != 0
            && Math.Abs(after - before) / Math.Abs(before) > LargeAmountChangeRatio)
            throw new ConfirmationRequiredException(
                $"Changing the total from {FormatAmount(before)} to {FormatAmount(after)} is a large change and needs confirmation.");

        TotalAmount = value;
        return Record(review, CorrectableField.TotalAmount, FormatAmount(current), FormatAmount(value), correctedByUserId);
    }

    public FieldCorrection? CorrectCurrency(Currency? value, Guid correctedByUserId, bool confirmLargeChange)
    {
        EnsureCorrectable();
        var review = ReviewFor(CorrectableField.Currency);

        var current = Currency;
        if (current == value) return null;

        // USD <-> LBP changes the meaning of every amount by orders of magnitude: always confirm.
        if (!confirmLargeChange && current is { } before && value is { } after)
            throw new ConfirmationRequiredException(
                $"Changing the currency from {before} to {after} needs confirmation.");

        Currency = value;
        return Record(review, CorrectableField.Currency, current?.ToString(), value?.ToString(), correctedByUserId);
    }

    private void EnsureCorrectable()
    {
        if (Status != DocumentStatus.Pending)
            throw new BusinessRuleException($"Only a Pending document can be corrected (current status: {Status}).");
        if (ExtractionStatus != ExtractionStatus.Completed)
            throw new BusinessRuleException("A document can only be corrected after extraction has completed.");
    }

    // Matching depends on these columns, so a value on the wrong document type
    // would create false links.
    private void EnsureFieldApplies(CorrectableField field)
    {
        switch (field)
        {
            case CorrectableField.CheckNumber when Type != DocumentType.PaymentVoucher:
                throw new BusinessRuleException("A check number only applies to a payment voucher.");
            case CorrectableField.UpstreamReferenceNumber when Type == DocumentType.PurchaseOrder:
                throw new BusinessRuleException("A purchase order has no upstream reference.");
        }
    }

    private ExtractedFieldReview ReviewFor(CorrectableField field) =>
        _fieldReviews.SingleOrDefault(r => r.FieldName == field.ToString())
        ?? throw new BusinessRuleException($"No extracted review exists for {field}.");

    private static FieldCorrection Record(
        ExtractedFieldReview review, CorrectableField field, string? oldValue, string? newValue, Guid userId)
    {
        review.RecordCorrection(newValue, userId);
        return new FieldCorrection(field.ToString(), oldValue, newValue);
    }

    private static string? FormatDate(DateOnly? d) => d?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static string? FormatAmount(decimal? a) => a?.ToString(CultureInfo.InvariantCulture);
}