namespace Infrastructure.Ai;

public sealed class GeminiOptions
{
    public const string SectionName = "Gemini";
    public string ApiKey { get; init; } = "";
    public string Model { get; init; } = "";     // deliberately no default: you choose, and it's visible
    public string BaseUrl { get; init; } = "https://generativelanguage.googleapis.com/";

    // Optional second model, used once after a transient failure of Model. Empty = no fallback.
    public string FallbackModel { get; init; } = "";

    // What the callers use: the fallback, or null when none is configured (or it equals Model).
    public string? Fallback =>
        string.IsNullOrWhiteSpace(FallbackModel) || FallbackModel == Model ? null : FallbackModel;
}