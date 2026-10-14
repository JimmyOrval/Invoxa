using Application.Abstractions;

namespace Presentation.Auth;

internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    // The claim exists only for an authenticated Firebase identity with an active AppUser,
    // so reaching a handler without it is a programming error, not a user error.
    public Guid UserId =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirst(AppClaims.UserId)?.Value, out var id)
            ? id
            : throw new InvalidOperationException("No authenticated application user on this request.");
}