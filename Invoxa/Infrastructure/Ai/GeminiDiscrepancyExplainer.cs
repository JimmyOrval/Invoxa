using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Application.Abstractions;
using Application.Exceptions;
using Application.Explanation;
using Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Infrastructure.Ai;

public sealed class GeminiDiscrepancyExplainer(
    HttpClient http, IOptions<GeminiOptions> options, ILogger<GeminiDiscrepancyExplainer> logger)
    : IDiscrepancyExplainer
{
    private static readonly JsonSerializerOptions RequestJson = new()
        { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

        public async Task<string> ExplainAsync(
        DiscrepancyFacts facts,
        ExplanationLanguage language,
        CancellationToken ct)
    {
        var body = new
        {
            systemInstruction = new { parts = new[] { new { text = ExplanationPrompts.System } } },
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text = ExplanationPrompts.Build(facts, language) } }
                }
            },
            generationConfig = new { temperature = 0 }
        };

        try
        {
            return await CallAsync(options.Value.Model, body, ct);
        }
        // Every failure here is one exception type, so any failure tries the second model once:
        // a cheap text call, and an empty or over-long answer from one model may be fine from the other.
        catch (ExplanationUnavailableException ex) when (options.Value.Fallback is { } fallback)
        {
            logger.LogWarning(ex, "Explanation with {Primary} failed; trying fallback {Fallback}.",
                options.Value.Model, fallback);
            var text = await CallAsync(fallback, body, ct);
            logger.LogInformation("Explanation completed with fallback model {Fallback}.", fallback);
            return text;
        }
    }

    private async Task<string> CallAsync(string model, object body, CancellationToken ct)
    {
        HttpResponseMessage response;
        try
        {
            response = await http.PostAsJsonAsync(
                $"v1beta/models/{model}:generateContent",
                body, RequestJson, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new ExplanationUnavailableException("Could not reach the AI service.", ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new ExplanationUnavailableException("The AI service timed out.", ex);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var detail = await response.Content.ReadAsStringAsync(ct);
                logger.LogWarning("Gemini ({Model}) returned {Status} for an explanation: {Detail}",
                    model, (int)response.StatusCode, detail.Length > 500 ? detail[..500] : detail);
                throw new ExplanationUnavailableException($"AI service returned HTTP {(int)response.StatusCode}.");
            }

            GeminiWire.Response? root;
            try
            {
                root = await response.Content.ReadFromJsonAsync<GeminiWire.Response>(ct);
            }
            catch (JsonException ex)
            {
                throw new ExplanationUnavailableException("The AI response could not be read.", ex);
            }

            if (root?.PromptFeedback?.BlockReason is { } blocked)
                throw new ExplanationUnavailableException($"The AI service declined the request ({blocked}).");

            var candidate = root?.Candidates?.FirstOrDefault()
                ?? throw new ExplanationUnavailableException("The AI service returned no content.");

            if (candidate.FinishReason is not (null or "STOP"))
                throw new ExplanationUnavailableException($"The AI response was incomplete ({candidate.FinishReason}).");

            var text = candidate.Content?.Parts?.FirstOrDefault(p => p.Text is not null)?.Text;
            return ExplanationResponseParser.Parse(text);
        }
    }
}