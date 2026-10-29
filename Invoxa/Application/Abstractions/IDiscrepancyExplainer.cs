using Application.Explanation;
using Domain.Enums;

namespace Application.Abstractions;

public interface IDiscrepancyExplainer
{
    // Returns validated plain text. Any failure throws ExplanationUnavailableException
    Task<string> ExplainAsync(DiscrepancyFacts facts, ExplanationLanguage language, CancellationToken ct);
}