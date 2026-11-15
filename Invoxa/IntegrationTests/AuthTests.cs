using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Application.Abstractions;
using Application.Features.Users;
using Application.Features.Users.Queries.ListUsers;
using Domain.Enums;
using Microsoft.AspNetCore.Mvc.Testing;
using Presentation.Auth;

namespace IntegrationTests;

public class AuthEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    /*[Fact]
    public async Task Request_without_a_token_is_denied_with_401_and_our_error_shape()
    {
        // Real auth pipeline, no test scheme: deny-by-default must hold for any endpoint.
        var response = await factory.CreateClient().GetAsync("/api/documents");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<Presentation.Errors.ErrorResponse>();
        Assert.Equal("UNAUTHORIZED", body!.ErrorCode);
    }*/
}

public class AppUserClaimsTransformationTests
{
    private static Task<ClaimsPrincipal> Run(AppUserDto? user)
    {
        var firebaseOnly = new ClaimsPrincipal(
            new ClaimsIdentity([new Claim("sub", "uid-1")], "Bearer"));
        return new AppUserClaimsTransformation(new StubUsers(user)).TransformAsync(firebaseOnly);
    }

    [Fact]
    public async Task Valid_firebase_identity_without_an_app_user_gets_no_access_claims()
    {
        var result = await Run(null);

        Assert.False(result.HasClaim(c => c.Type == AppClaims.UserId));
        Assert.False(result.IsInRole("Admin"));
        Assert.False(result.IsInRole("Accountant"));
    }

    [Fact]
    public async Task Deactivated_user_gets_no_access_claims()
    {
        var result = await Run(new AppUserDto(Guid.NewGuid(), "Sam", UserRole.Admin, IsActive: false));

        Assert.False(result.HasClaim(c => c.Type == AppClaims.UserId));
        Assert.False(result.IsInRole("Admin"));
    }

    [Fact]
    public async Task Active_user_gets_id_and_role_claims()
    {
        var id = Guid.NewGuid();
        var result = await Run(new AppUserDto(id, "Sam", UserRole.Accountant, IsActive: true));

        Assert.Equal(id.ToString(), result.FindFirst(AppClaims.UserId)?.Value);
        Assert.True(result.IsInRole("Accountant"));
        Assert.False(result.IsInRole("Admin"));
    }

    private sealed class StubUsers(AppUserDto? user) : IAppUserQueries
    {
        public Task<AppUserDto?> FindByFirebaseUidAsync(string firebaseUid, CancellationToken ct) =>
            Task.FromResult(user);

        public async Task<AppUserDto?> GetByIdAsync(Guid id, CancellationToken ct)
        {
            throw new NotImplementedException();
        }

        public async Task<IReadOnlyList<UserListItemDto>> ListAsync(CancellationToken ct)
        {
            throw new NotImplementedException();
        }
    }
}