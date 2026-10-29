namespace Presentation.Errors;

public static class ErrorCodes
{
    public const string Validation = "VALIDATION_ERROR";

    public const string NotFound = "NOT_FOUND";

    public const string BusinessRule = "BUSINESS_RULE";

    public const string Internal = "INTERNAL_SERVER_ERROR";
    
    public const string Unauthorized = "UNAUTHORIZED";
    
    public const string Forbidden = "FORBIDDEN";
    
    public const string Storage = "STORAGE_ERROR";
    
    public const string ConfirmationRequired = "CONFIRMATION_REQUIRED";
    
    public const string ConcurrentModification = "CONCURRENT_MODIFICATION";
    
    public const string ExplanationUnavailable = "EXPLANATION_UNAVAILABLE";
}