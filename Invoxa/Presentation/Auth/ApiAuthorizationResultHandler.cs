using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Presentation.Errors;

namespace Presentation.Auth;

// Without this, denied requests return an empty 401/403. Writing our ErrorResponse keeps every
// failure on one shape, which the React i18n layer maps by code.
internal sealed class ApiAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
{
    public async Task HandleAsync(
        RequestDelegate next, HttpContext context,
        AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Succeeded)
        {
            await next(context);
            return;
        }

        // Challenged = no valid identity (401). Otherwise, the identity is valid but not allowed (403).
        if (authorizeResult.Challenged)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.Headers.WWWAuthenticate = "Bearer";
            await context.Response.WriteAsJsonAsync(new ErrorResponse(
                ErrorCodes.Unauthorized, "Authentication is required.", context.TraceIdentifier));
            return;
        }

        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.Response.WriteAsJsonAsync(new ErrorResponse(
            ErrorCodes.Forbidden, "You do not have access to this resource.", context.TraceIdentifier));
    }
}