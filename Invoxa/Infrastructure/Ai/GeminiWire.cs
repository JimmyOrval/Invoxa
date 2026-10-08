namespace Infrastructure.Ai;

public static class GeminiWire
{
    // response envelope (camelCase)
    public sealed record Response(List<Candidate>? Candidates, PromptFeedback? PromptFeedback);
    public sealed record Candidate(CandidateContent? Content, string? FinishReason);
    public sealed record CandidateContent(List<Part>? Parts);
    public sealed record Part(string? Text);
    public sealed record PromptFeedback(string? BlockReason);

    // the JSON the model produces under our schema (snake_case)
    public sealed record Field<T>(T Value, double? Confidence, string? Source);
    public sealed record Line(string? Description, decimal? Quantity, decimal? UnitPrice);
    public sealed record Extra(string? Label, string? Value);
    public sealed record Payload(
        bool MatchesExpectedType, string? MismatchReason,
        Field<string?>? VendorName, Field<string?>? VendorTaxId, Field<string?>? DocumentNumber,
        Field<string?>? IssueDate, Field<decimal?>? TotalAmount, Field<string?>? Currency,
        Field<string?>? UpstreamReferenceNumber, Field<string?>? CheckNumber,
        List<Line>? LineItems, List<Extra>? ExtraFields, string? ImageQuality);
}