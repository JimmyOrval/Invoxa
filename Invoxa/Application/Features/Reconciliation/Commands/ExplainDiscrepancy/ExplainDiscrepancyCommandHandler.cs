using Application.Abstractions;
using Application.Exceptions;
using Application.Explanation;
using MediatR;

namespace Application.Features.Reconciliation.Commands.ExplainDiscrepancy;

public sealed class ExplainDiscrepancyCommandHandler(
    IDiscrepancyRepository discrepancies, IReconciliationQueries queries, IDiscrepancyExplainer explainer)
    : IRequestHandler<ExplainDiscrepancyCommand, ExplanationDto>
{
    public async Task<ExplanationDto> Handle(ExplainDiscrepancyCommand request, CancellationToken ct)
    {
        var language = request.Language!.Value; // the validator guarantees it

        var discrepancy = await discrepancies.GetAsync(request.DiscrepancyId, ct)
                          ?? throw new NotFoundException("Discrepancy", request.DiscrepancyId);

        // Paid once: the stored text is for these exact facts (same row = same fingerprint).
        if (discrepancy.ExplanationText is { } stored
            && discrepancy.ExplanationLanguage == language
            && discrepancy.ExplainedAt is { } storedAt)
            return new ExplanationDto(stored, language, storedAt);

        var ids = new[] { discrepancy.DocumentId }.Concat(discrepancy.RelatedDocumentIds).Distinct().ToList();
        var documents = await queries.GetDocumentsForExplanationAsync(ids, ct);

        var facts = DiscrepancyFactsBuilder.Build(new ExplanationInput(
            discrepancy.Type, discrepancy.Link, discrepancy.Reference, documents));

        // Any AI failure throws ExplanationUnavailableException before anything on the row changes.
        var text = await explainer.ExplainAsync(facts, language, ct);

        discrepancy.RecordExplanation(text, language);
        try
        {
            await discrepancies.SaveChangesAsync(ct);
        }
        catch (ConcurrentModificationException)
        {
            // The AI call takes seconds; someone may have decided this discrepancy meanwhile.
            // Their decision wins: return the text we generated, just don't cache it.
        }

        return new ExplanationDto(text, language, discrepancy.ExplainedAt!.Value);
    }
}