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

        try
        {
            return await CallAsync(options.Value.Model, body, type, ct);
        }
        // Only a transient failure (503, 429, timeout, unparseable answer) tries the second model.
        // A permanent one (bad key, bad request, a blocked or truncated answer) would fail the same way
        // and would hide a real configuration problem.
        catch (ExtractionException ex) when (ex.IsTransient && options.Value.Fallback is { } fallback)
        {
            logger.LogWarning(ex, "Extraction with {Primary} failed transiently; trying fallback {Fallback}.",
                options.Value.Model, fallback);
            var outcome = await CallAsync(fallback, body, type, ct);
            logger.LogInformation("Extraction completed with fallback model {Fallback}.", fallback);
            return outcome;
        }
    }

    // One attempt against one model: the HTTP call, the checks on the answer, and the mapping.
    private async Task<ExtractionOutcome> CallAsync(string model, object body, DocumentType type, CancellationToken ct)
    {
        HttpResponseMessage response;
        try
        {
            response = await http.PostAsJsonAsync(
                $"v1beta/models/{model}:generateContent", body, RequestJson, ct);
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
                logger.LogWarning("Gemini ({Model}) returned {Status}: {Detail}", model, code,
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
                return Map(payload, type);
            }
            catch (JsonException ex)
            {
                throw new ExtractionException("The AI response could not be parsed.", isTransient: true, ex);
            }
        }
    }
    
    private static ExtractionOutcome Map(GeminiWire.Payload p, DocumentType selected)
    {
        if (TypeMismatchReason(selected, DetectedTypeOf(p.DetectedType)) is { } mismatch)
            return new WrongDocumentType(mismatch);
        if (Clean(p.UnsupportedReason, 500) is { } unsupported)
            return new WrongDocumentType(unsupported);

        var lines = new List<ExtractedLine>();
        var skipped = 0;
        foreach (var l in p.LineItems ?? [])
        {
            var desc = Clean(l.Description, 500);
            if (desc is null || Money(l.Quantity) is not { } qty || Money(l.UnitPrice) is not { } price)
            { skipped++; continue; }
            lines.Add(new ExtractedLine(desc, qty, price));
        }

        var extras = new Dictionary<string, string>();
        foreach (var e in (p.ExtraFields ?? []).Take(50))
            if (Clean(e.Label, 100) is { } label && Clean(e.Value, 500) is { } value)
                extras.TryAdd(label, value);
        if (skipped > 0) extras["Skipped line items"] = skipped.ToString();

        return new ExtractedDocument(
            Text(p.VendorName?.Value, p.VendorName?.Confidence, p.VendorName?.Source, 200),
            Text(p.VendorTaxId?.Value, p.VendorTaxId?.Confidence, p.VendorTaxId?.Source, 100),
            Text(p.DocumentNumber?.Value, p.DocumentNumber?.Confidence, p.DocumentNumber?.Source, 100),
            Date(p.IssueDate?.Value, p.IssueDate?.Confidence, p.IssueDate?.Source),
            Amount(p.TotalAmount?.Value, p.TotalAmount?.Confidence, p.TotalAmount?.Source),
            CurrencyOf(p.Currency?.Value, p.Currency?.Confidence, p.Currency?.Source),
            Text(p.UpstreamReferenceNumber?.Value, p.UpstreamReferenceNumber?.Confidence, p.UpstreamReferenceNumber?.Source, 100),
            Text(p.CheckNumber?.Value, p.CheckNumber?.Confidence, p.CheckNumber?.Source, 100),
            lines, extras, ImageQualityOf(p.ImageQuality));
    }
}