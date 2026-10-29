using Application.Exceptions;
using Domain.Entities;

namespace Application.Explanation;

public static class ExplanationResponseParser
{
    public const int MaxLength = Discrepancy.MaxExplanationLength; // same cap as the column

    /// <summary>Returns the trimmed text, or throws. An over-long answer is refused, never cut mid-sentence.</summary>
    public static string Parse(string? raw)
    {
        var text = raw?.Trim();

        if (string.IsNullOrEmpty(text))
            throw new ExplanationUnavailableException("The AI service returned an empty explanation.");

        return text.Length > MaxLength
            ? throw new ExplanationUnavailableException("The AI explanation was longer than allowed.")
            : text;
    }
}