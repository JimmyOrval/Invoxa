namespace Domain.Exceptions;

// A large edit that was not explicitly confirmed. Mapped to 409 CONFIRMATION_REQUIRED.
public sealed class ConfirmationRequiredException(string message) : Exception(message);