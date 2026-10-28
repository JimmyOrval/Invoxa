using Domain.Entities;
using Domain.Enums;

namespace UnitTests;

internal static class TestDocuments
{
    // Pending invoice whose extraction has completed, with a review row for each correctable field.
    public static Document ExtractedInvoice()
    {
        var doc = new Document(Guid.NewGuid(), DocumentType.Invoice, "documents/test.pdf");
        doc.StartExtraction();
        doc.ApplyExtractedFields(
            vendorName: "ACME SARL", vendorTaxId: "123456",
            documentNumber: "INV-1", issueDate: new DateOnly(2026, 10, 1),
            totalAmount: 100m, currency: Currency.USD,
            upstreamReferenceNumber: null, checkNumber: null,
            extraFields: null, lineItems: null,
            fieldConfidences:
            [
                new Document.FieldConfidence("Vendor", "ACME SARL", 1, FieldSource.Printed),
                new Document.FieldConfidence("VendorTaxId", "123456", 1, FieldSource.Printed),
                new Document.FieldConfidence("DocumentNumber", "INV-1", 1, FieldSource.Printed),
                new Document.FieldConfidence("IssueDate", "2026-10-01", 1, FieldSource.Printed),
                new Document.FieldConfidence("TotalAmount", "100", 1, FieldSource.Printed),
                new Document.FieldConfidence("Currency", "USD", 1, FieldSource.Printed),
                new Document.FieldConfidence("UpstreamReferenceNumber", null, 1, FieldSource.NotPresent),
                new Document.FieldConfidence("CheckNumber", null, 1, FieldSource.NotPresent)
            ]);
        return doc;
    }
    
    // A Verified document of any type with every required field present (optionally Closed)
    public static Document Verified(DocumentType type, bool closed = false)
    {
        var doc = new Document(Guid.NewGuid(), type, "documents/test.pdf");
        doc.StartExtraction();
        doc.ApplyExtractedFields(
            vendorName: "ACME SARL", vendorTaxId: "123456",
            documentNumber: "N-1", issueDate: new DateOnly(2026, 10, 1),
            totalAmount: 100m, currency: Currency.USD,
            upstreamReferenceNumber: null, checkNumber: null,
            extraFields: null, lineItems: null);
        doc.Verify(Guid.NewGuid());
        if (closed) doc.Close();
        return doc;
    }
}