using Application.Abstractions;
using Application.Common;
using Application.Features.Documents.Queries.GetDocument;
using Application.Features.Documents.Queries.ListDocuments;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Queries;

internal sealed class DocumentQueries(InvoxaDbContext db) : IDocumentQueries
{
    public async Task<DocumentDetailDto?> GetByIdAsync(Guid id, CancellationToken ct)
    {
        // Three small queries instead of one big projection: two collection navigations
        // (line items x field reviews) in a single query would multiply rows against each
        // other (cartesian product). Each query here is a trivial-indexed lookup.
        var doc = await db.Documents
            .AsNoTracking()
            .Where(d => d.Id == id)
            .Select(d => new
            {
                d.Id,
                d.Type,
                d.Status,
                d.ExtractionStatus,
                d.ExtractionError,
                d.RejectionReason,
                d.ImageQuality,
                d.CreatedAt,
                d.DocumentNumber,
                d.IssueDate,
                d.TotalAmount,
                d.Currency,
                d.UpstreamReferenceNumber,
                d.CheckNumber,
                d.ExtraFields,
                d.VendorName,
                d.VendorTaxId,
                d.VendorId,
                LinkedVendorName = d.Vendor != null ? d.Vendor.Name : null,
                LinkedVendorTaxId = d.Vendor != null ? d.Vendor.TaxId : null
            })
            .FirstOrDefaultAsync(ct);
 
        if (doc is null) return null;
 
        var lineItems = await db.Set<LineItem>()
            .AsNoTracking()
            .Where(li => li.DocumentId == id)
            .OrderBy(li => li.Position)
            .Select(li => new LineItemDto(li.Description, li.Quantity, li.UnitPrice))
            .ToListAsync(ct);
 
        var reviews = await db.Set<ExtractedFieldReview>()
            .AsNoTracking()
            .Where(r => r.DocumentId == id)
            .OrderBy(r => r.FieldName)
            .Select(r => new FieldReviewDto(
                r.FieldName,
                r.AiValue,
                r.Confidence,
                r.Source,
                r.WasCorrected,
                r.CorrectedValue))
            .ToListAsync(ct);
 
        var vendor = doc.VendorId is { } vendorId
            ? new VendorDto(vendorId, doc.LinkedVendorName!, doc.LinkedVendorTaxId)
            : null;

        return new DocumentDetailDto(
            doc.Id, doc.Type, doc.Status, doc.ExtractionStatus, doc.ExtractionError, doc.RejectionReason,
            doc.ImageQuality, doc.CreatedAt, doc.VendorName, doc.VendorTaxId, vendor,
            doc.DocumentNumber, doc.IssueDate, doc.TotalAmount,
            doc.Currency, doc.UpstreamReferenceNumber, doc.CheckNumber, doc.ExtraFields, lineItems, reviews);
    }
 
    public async Task<PagedResult<DocumentListItemDto>> ListAsync(
        DocumentStatus? status, DocumentType? type, int page, int pageSize, CancellationToken ct)
    {
        var query = db.Documents.AsNoTracking();
 
        if (status.HasValue) query = query.Where(d => d.Status == status.Value);
        if (type.HasValue) query = query.Where(d => d.Type == type.Value);
 
        var total = await query.CountAsync(ct);
 
        // Newest first; ID as tiebreaker so paging never skips or repeats rows with equal timestamps.
        var items = await query
            .OrderByDescending(d => d.CreatedAt)
            .ThenByDescending(d => d.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(d => new DocumentListItemDto(
                d.Id, d.Type, d.Status, d.ExtractionStatus,
                d.VendorName,
                d.DocumentNumber, d.IssueDate, d.TotalAmount, d.Currency, d.CreatedAt))
            .ToListAsync(ct);
 
        return new PagedResult<DocumentListItemDto>(items, total, page, pageSize);
    }

    public async Task<string?> GetFileKeyAsync(Guid id, CancellationToken ct)
    {
        return await db.Documents
            .AsNoTracking()
            .Where(d => d.Id == id)
            .Select(d => d.FileKey)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<bool> HasPossibleDuplicateAsync(Guid id, CancellationToken ct)
    {
        var doc = await db.Documents
            .AsNoTracking()
            .Where(d => d.Id == id)
            .Select(d => new
            {
                d.Type,
                d.VendorName,
                d.VendorTaxId,
                d.DocumentNumber,
                d.TotalAmount,
                d.IssueDate,
                d.Currency
            })
            .FirstOrDefaultAsync(ct);

        if (doc is null) return false;
        
        var name = NormalizeKey(doc.VendorName);
        var taxId = NormalizeKey(doc.VendorTaxId);

        // Without any vendor identity there is no safe basis for comparison
        if (name is null && taxId is null) return false;

        // Same type, not rejected. Vendor identity is compared in memory because
        // normalization has no SQL equivalent; fine at single-business scale.
        var candidates = await db.Documents
            .AsNoTracking()
            .Where(d => d.Id != id
                        && d.Type == doc.Type
                        && d.Status != DocumentStatus.Rejected)
            .Select(d => new
            {
                d.VendorName,
                d.VendorTaxId,
                d.DocumentNumber,
                d.TotalAmount,
                d.IssueDate,
                d.Currency
            })
            .ToListAsync(ct);

        var number = NormalizeKey(doc.DocumentNumber);

        return candidates.Any(c =>
            IsSameVendor(name, taxId, c.VendorName, c.VendorTaxId)
            && (number is not null && NormalizeKey(c.DocumentNumber) == number)
            || (doc.TotalAmount.HasValue && doc.IssueDate.HasValue
                                         && c.TotalAmount == doc.TotalAmount
                                         && c.IssueDate == doc.IssueDate
                                         && c.Currency == doc.Currency));
    }
    
    private static bool IsSameVendor(string? name, string? taxId, string? otherName, string? otherTaxId)
    {
        var otherNameKey = NormalizeKey(otherName);
        var otherTaxKey = NormalizeKey(otherTaxId);
        return (taxId is not null && taxId == otherTaxKey)
               || (name is not null && name == otherNameKey);
    }

// Letters and digits only, uppercase: "INV-7" = "inv 7", "Acme SARL" = "ACME S.A.R.L."
    private static string? NormalizeKey(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var normalized = new string(value.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        return normalized.Length == 0 ? null : normalized;
    }
}