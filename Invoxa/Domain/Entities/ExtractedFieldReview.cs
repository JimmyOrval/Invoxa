namespace Domain.Entities;

public class ExtractedFieldReview
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid DocumentId { get; private set; }
    public string FieldName { get; private set; }
    public string? AiValue { get; private set; }
    public double Confidence { get; private set; }
    public bool WasCorrected { get; private set; }

    internal ExtractedFieldReview(Guid documentId, string fieldName, string? aiValue, double confidence)
    {
        DocumentId = documentId; FieldName = fieldName; AiValue = aiValue; Confidence = confidence;
    }
}