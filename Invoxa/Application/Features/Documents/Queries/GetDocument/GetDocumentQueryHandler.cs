using Application.Abstractions;
using Application.Exceptions;
using Application.Review;
using Domain.Enums;
using MediatR;

namespace Application.Features.Documents.Queries.GetDocument;

public sealed class GetDocumentQueryHandler(IDocumentQueries queries)
    : IRequestHandler<GetDocumentQuery, DocumentDetailDto>
{
    public async Task<DocumentDetailDto> Handle(GetDocumentQuery request, CancellationToken ct)
    {
        var doc = await queries.GetByIdAsync(request.Id, ct)
                  ?? throw new NotFoundException("Document", request.Id);

        // Flags exist to direct a reviewer, so they only apply while a document awaits review.
        if (doc.Status != DocumentStatus.Pending || doc.ExtractionStatus != ExtractionStatus.Completed)
            return doc;

        var hasDuplicate = await queries.HasPossibleDuplicateAsync(doc.Id, ct);

        var input = new ReviewInput(
            doc.Type,
            doc.ImageQuality,
            doc.Vendor?.Name,
            doc.DocumentNumber,
            doc.IssueDate,
            doc.TotalAmount,
            doc.Currency,
            [.. doc.LineItems.Select(l => new ReviewLine(l.Quantity, l.UnitPrice))],
            [
                .. doc.FieldReviews.Select(f =>
                    new ReviewFieldInfo(
                        f.FieldName,
                        f.Confidence,
                        f.Source,
                        f.WasCorrected))
            ],
            hasDuplicate);

        // UTC is fine: the date plausibility check already allows one day into the future,
        // which absorbs Beirut's UTC+2/+3 offset.
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        return doc with { Flags = ReviewFlagEvaluator.Evaluate(input, today) };
    }
}