using System.Security.Claims;
using Application.Abstractions;
using Microsoft.AspNetCore.Authentication;

namespace Presentation.Auth;

// Runs after JwtBearer has proven the token is genuine. This is where identity (Firebase)
// becomes access (our AppUser): no active AppUser means no claims, so the fallback policy denies.
public sealed class AppUserClaimsTransformation(IAppUserQueries users) : IClaimsTransformation
{
    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity?.IsAuthenticated != true) return principal;

        // ASP.NET may call this more than once per request.
        if (principal.HasClaim(c => c.Type == AppClaims.UserId)) return principal;

        var uid = principal.FindFirst("sub")?.Value;
        if (string.IsNullOrEmpty(uid)) return principal;

        var user = await users.FindByFirebaseUidAsync(uid, CancellationToken.None);
        if (user is not { IsActive: true }) return principal;

        var identity = new ClaimsIdentity();
        identity.AddClaim(new Claim(AppClaims.UserId, user.Id.ToString()));
        identity.AddClaim(new Claim(ClaimTypes.Role, user.Role.ToString()));
        principal.AddIdentity(identity);

        return principal;
    }
}