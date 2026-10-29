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

        HttpResponseMessage response;
        try
        {
            response = await http.PostAsJsonAsync(
                $"v1beta/models/{options.Value.Model}:generateContent",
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
                logger.LogWarning("Gemini returned {Status} for an explanation: {Detail}",
                    (int)response.StatusCode, detail.Length > 500 ? detail[..500] : detail);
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