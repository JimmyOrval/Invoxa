namespace Domain.Records;

// What a correction changed, returned by Document so the caller can write the audit row.
public sealed record FieldCorrection(string FieldName, string? OldValue, string? NewValue);