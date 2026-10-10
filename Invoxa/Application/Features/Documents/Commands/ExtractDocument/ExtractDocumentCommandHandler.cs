using System.Globalization;
using Application.Abstractions;
using Application.Exceptions;
using Application.Extraction;
using Domain.Entities;
using Domain.Enums;
using Domain.Records;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.Features.Documents.Commands.ExtractDocument;

public class ExtractDocumentCommandHandler(
    IDocumentRepository documents, IVendorRepository vendors, IDocumentStorage storage,
    IDocumentExtractor extractor, ILogger<ExtractDocumentCommandHandler> logger)
    : IRequestHandler<ExtractDocumentCommand>
{
    public async Task Handle(ExtractDocumentCommand request, CancellationToken ct)
    {
        var doc = await documents.GetForExtractionAsync(request.DocumentId, ct);
        if (doc is null)
        {
            logger.LogWarning("Extraction skipped: document {DocumentId} no longer exists", request.DocumentId);
            return;
        }
        // duplicate delivery or already handled: never pay for the same extraction twice
        if (doc.Status != DocumentStatus.Pending || doc.ExtractionStatus == ExtractionStatus.Completed)
            return;

        doc.StartExtraction();
        await documents.SaveChangesAsync(ct);

        try
        {
            var bytes = await storage.DownloadAsync(doc.FileKey, ct);
            var outcome = await extractor.ExtractAsync(doc.Type, bytes, MimeTypeOf(doc.FileKey), ct);

            switch (outcome)
            {
                case WrongDocumentType wrong:
                    doc.RejectFromExtraction(wrong.Reason);
                    break;
                case ExtractedDocument ex:
                    doc.ApplyExtractedFields(
                        await ResolveVendorAsync(ex, ct),
                        ex.DocumentNumber.Value, ex.IssueDate.Value, ex.TotalAmount.Value, ex.Currency.Value,
                        ex.UpstreamReferenceNumber.Value, ex.CheckNumber.Value, ex.ExtraFields,
                        ex.LineItems.Select(l =>
                            new LineItemData(l.Description,l.Quantity, l.UnitPrice)),
                        Confidences(ex),
                        ex.ImageQuality);
                    break;
            }
            await documents.SaveChangesAsync(ct);
        }
        catch (ExtractionException ex) when (ex is { IsTransient: false })
        {
            logger.LogWarning(ex, "Extraction failed permanently for {DocumentId}", doc.Id);
            await FailAsync(doc, ex.Message, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Extraction attempt failed for {DocumentId}", doc.Id);
            if (!request.IsFinalAttempt) throw;   // Hangfire retries with backoff
            await FailAsync(doc, "Extraction could not be completed after several attempts.", ct);
        }
    }

    private async Task FailAsync(Document doc, string message, CancellationToken ct)
    {
        doc.MarkExtractionFailed(message);
        await documents.SaveChangesAsync(ct);
    }

    private async Task<Guid?> ResolveVendorAsync(ExtractedDocument ex, CancellationToken ct)
    {
        var name = ex.VendorName.Value;
        if (name is null) return null;

        var vendor = await vendors.FindAsync(ex.VendorTaxId.Value, name, ct);
        if (vendor is not null)
        {
            if (vendor.TaxId is null && ex.VendorTaxId.Value is { } taxId)
                vendor.TaxId = taxId;
            return vendor.Id;
        }
        vendor = new Vendor { Name = name, TaxId = ex.VendorTaxId.Value };
        await vendors.AddAsync(vendor, ct);   // same scoped DbContext: saved with the document
        return vendor.Id;
    }

    private static IEnumerable<Document.FieldConfidence> Confidences(ExtractedDocument e) =>
    [
        new("Vendor",
            e.VendorName.Value, e.VendorName.Confidence, e.VendorName.Source),
        new("VendorTaxId",
            e.VendorTaxId.Value, e.VendorTaxId.Confidence, e.VendorTaxId.Source),
        new("DocumentNumber",
            e.DocumentNumber.Value, e.DocumentNumber.Confidence, e.DocumentNumber.Source),
        new("IssueDate",
            e.IssueDate.Value?.ToString("yyyy-MM-dd"),e.IssueDate.Confidence, e.IssueDate.Source),
        new("TotalAmount",
            e.TotalAmount.Value?.ToString(CultureInfo.InvariantCulture), e.TotalAmount.Confidence, e.TotalAmount.Source),
        new("Currency",
            e.Currency.Value?.ToString(), e.Currency.Confidence, e.Currency.Source),
        new("UpstreamReferenceNumber",
            e.UpstreamReferenceNumber.Value, e.UpstreamReferenceNumber.Confidence, e.UpstreamReferenceNumber.Source),
        new("CheckNumber",
            e.CheckNumber.Value, e.CheckNumber.Confidence, e.CheckNumber.Source)
    ];

    private static string MimeTypeOf(string key) => Path.GetExtension(key).ToLowerInvariant() switch
    {
        ".pdf" => "application/pdf",
        ".png" => "image/png",
        ".jpg" or ".jpeg" => "image/jpeg",
        _ => throw new ExtractionException("Unsupported stored file type.", isTransient: false)
    };
}