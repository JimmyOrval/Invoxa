namespace Presentation.Errors;

public sealed record ErrorResponse(
    string ErrorCode,
    string ErrorMessage,
    string TraceId,
    IDictionary<string, string[]>? Errors = null);