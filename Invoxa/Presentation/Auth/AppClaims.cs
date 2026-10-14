namespace Presentation.Auth;

public static class AppClaims
{
    // Our internal AppUser id. Its presence means "Firebase identity AND an active AppUser".
    public const string UserId = "app_user_id";
}