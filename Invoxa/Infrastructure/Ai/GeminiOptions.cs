namespace Infrastructure.Ai;

public sealed class GeminiOptions
{
    public const string SectionName = "Gemini";
    public string ApiKey { get; init; } = "";
    public string Model { get; init; } = "";     // deliberately no default: you choose, and it's visible
    public string BaseUrl { get; init; } = "https://generativelanguage.googleapis.com/";
}