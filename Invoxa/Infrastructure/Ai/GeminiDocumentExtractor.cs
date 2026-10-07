using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Application.Abstractions;
using Application.Exceptions;
using Application.Extraction;
using Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using static Application.Extraction.ExtractionValueParsers;

namespace Infrastructure.Ai;

public sealed class GeminiDocumentExtractor(
    HttpClient http, IOptions<GeminiOptions> options, ILogger<GeminiDocumentExtractor> logger)
    : IDocumentExtractor
{
    private static readonly JsonSerializerOptions RequestJson = new()
        { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    private static readonly JsonSerializerOptions PayloadJson = new()
        { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower, PropertyNameCaseInsensitive = true };

    public async Task<ExtractionOutcome> ExtractAsync(DocumentType type, byte[] file, string mimeType, CancellationToken ct)
    {
        var body = new
        {
            systemInstruction = new { parts = new[] { new { text = ExtractionPrompts.System } } },
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new object[]
                    {
                        new { inlineData = new { mimeType, data = Convert.ToBase64String(file) } },
                        new { text = ExtractionPrompts.For(type) }
                    }
                }
            },
            generationConfig = new
            {
                temperature = 0,
                responseMimeType = "application/json",
                responseSchema = ExtractionSchema.Value
            }
        };

        HttpResponseMessage response;
        try
        {
            response = await http.PostAsJsonAsync(
                $"v1beta/models/{options.Value.Model}:generateContent", body, RequestJson, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new ExtractionException("Could not reach the AI service.", isTransient: true, ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new ExtractionException("The AI service timed out.", isTransient: true, ex);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var code = (int)response.StatusCode;
                var detail = await response.Content.ReadAsStringAsync(ct);
                logger.LogWarning("Gemini returned {Status}: {Detail}", code,
                    detail.Length > 500 ? detail[..500] : detail);
                // 408/429/5xx are worth retrying; 400/401/403/404 mean our config or request is wrong
                throw new ExtractionException($"AI service returned HTTP {code}.",
                    isTransient: code is 408 or 429 or >= 500);
            }

            var root = await response.Content.ReadFromJsonAsync<GeminiWire.Response>(ct);

            if (root?.PromptFeedback?.BlockReason is { } blocked)
                throw new ExtractionException($"The AI service declined the document ({blocked}).", false);

            var candidate = root?.Candidates?.FirstOrDefault();
            if (candidate?.FinishReason is not (null or "STOP"))
                throw new ExtractionException($"The AI response was incomplete ({candidate!.FinishReason}).", false);

            var text = candidate?.Content?.Parts?.FirstOrDefault(p => p.Text is not null)?.Text
                ?? throw new ExtractionException("The AI service returned no content.", isTransient: true);

            try
            {
                var payload = JsonSerializer.Deserialize<GeminiWire.Payload>(text, PayloadJson)
                    ?? throw new JsonException("Empty payload.");
                return Map(payload);
            }
            catch (JsonException ex)
            {
                throw new ExtractionException("The AI response could not be parsed.", isTransient: true, ex);
            }
        }
    }
    
    private static ExtractionOutcome Map(GeminiWire.Payload p)
    {
        if (!p.MatchesExpectedType)
            return new WrongDocumentType(Text(p.MismatchReason, 1, 500).Value
                                         ?? "The document does not match the selected type.");

        var lines = new List<ExtractedLine>();
        var skipped = 0;
        foreach (var l in p.LineItems ?? [])
        {
            var desc = Text(l.Description, 1, 500).Value;
            if (desc is null || Money(l.Quantity) is not { } qty || Money(l.UnitPrice) is not { } price)
            { skipped++; continue; }
            lines.Add(new ExtractedLine(desc, qty, price));
        }

        var extras = new Dictionary<string, string>();
        foreach (var e in (p.ExtraFields ?? []).Take(50))
            if (Text(e.Label, 1, 100).Value is { } label && Text(e.Value, 1, 500).Value is { } value)
                extras.TryAdd(label, value);
        if (skipped > 0) extras["Skipped line items"] = skipped.ToString();   // make the gap visible to a reviewer

        return new ExtractedDocument(
            Text(p.VendorName?.Value, p.VendorName?.Confidence, 200),
            Text(p.VendorTaxId?.Value, p.VendorTaxId?.Confidence, 100),
            Text(p.DocumentNumber?.Value, p.DocumentNumber?.Confidence, 100),
            Date(p.IssueDate?.Value, p.IssueDate?.Confidence),
            Amount(p.TotalAmount?.Value, p.TotalAmount?.Confidence),
            CurrencyOf(p.Currency?.Value, p.Currency?.Confidence),
            Text(p.UpstreamReferenceNumber?.Value, p.UpstreamReferenceNumber?.Confidence, 100),
            Text(p.CheckNumber?.Value, p.CheckNumber?.Confidence, 100),
            lines, extras);
    }
}