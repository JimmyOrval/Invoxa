using Application.Abstractions;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Auth;

// Creates the first Admin from configuration so the system is never locked out of its own
// user management. Only the UID configured in secrets can be bootstrapped; an existing row is
// never modified (no silent re-promotion or reactivation).
internal sealed class AdminBootstrapper(
    IServiceScopeFactory scopes,
    IConfiguration config,
    ILogger<AdminBootstrapper> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        var uid = config["Auth:BootstrapAdminUid"]?.Trim();
        if (string.IsNullOrEmpty(uid)) return;

        await using var scope = scopes.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<IAppUserRepository>();

        if (await users.ExistsAsync(uid, ct)) return;

        await users.AddAsync(new AppUser(Guid.NewGuid(), uid, "Admin", UserRole.Admin), ct);
        await users.SaveChangesAsync(ct);

        logger.LogInformation("Bootstrapped the initial admin user.");
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}