namespace Application.Exceptions;

// Any failure to obtain a usable AI explanation. Maps to 502 EXPLANATION_UNAVAILABLE
public sealed class ExplanationUnavailableException(string message, Exception? inner = null)
    : Exception(message, inner);