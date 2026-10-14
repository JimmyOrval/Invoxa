namespace Domain.Enums;

// Names match ExtractedFieldReview.FieldName exactly. Vendor and VendorTaxId are deliberately
// absent: they are corrected together with Verify-time vendor resolution
public enum CorrectableField
{
    DocumentNumber,
    IssueDate,
    TotalAmount,
    Currency,
    UpstreamReferenceNumber,
    CheckNumber
}