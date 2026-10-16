namespace Domain.Enums;

// Names match ExtractedFieldReview.FieldName exactly (Document.ReviewFor looks rows up by name)
public enum CorrectableField
{
    Vendor,
    VendorTaxId,
    DocumentNumber,
    IssueDate,
    TotalAmount,
    Currency,
    UpstreamReferenceNumber,
    CheckNumber
}