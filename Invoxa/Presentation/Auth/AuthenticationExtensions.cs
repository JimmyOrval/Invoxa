using Application.Abstractions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

namespace Presentation.Auth;

public static class AuthenticationExtensions
{
    public static IServiceCollection AddInvoxaAuthentication(
        this IServiceCollection services, IConfiguration config)
    {
        var projectId = config["Firebase:ProjectId"]
                        ?? throw new InvalidOperationException("Missing config 'Firebase:ProjectId'.");
        var issuer = $"https://securetoken.google.com/{projectId}";

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(o =>
            {
                // Authority makes ASP.NET fetch and rotate Google's signing keys by itself.
                o.Authority = issuer;
                // Keep claim names exactly as Firebase sends them ("sub", not NameIdentifier).
                o.MapInboundClaims = false;
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = issuer,
                    ValidateAudience = true,
                    ValidAudience = projectId,
                    ValidateLifetime = true
                };
            });

        services.AddScoped<IClaimsTransformation, AppUserClaimsTransformation>();
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, ApiAuthorizationResultHandler>();

        // Deny by default: any endpoint without its own [Authorize]/[AllowAnonymous] needs a
        // valid token AND an active AppUser.
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .RequireClaim(AppClaims.UserId)
                .Build());

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();
        
        return services;
    }
}