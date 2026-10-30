using Application.Abstractions;
using Application.Exceptions;
using Domain.Entities;
using Domain.Enums;
using MediatR;

namespace Application.Features.Users.Commands.DeactivateUser;

public sealed class DeactivateUserCommandHandler(
    IAppUserRepository users, IAuditLogWriter audit, ICurrentUser currentUser)
    : IRequestHandler<DeactivateUserCommand>
{
    public async Task Handle(DeactivateUserCommand request, CancellationToken ct)
    {
        var user = await users.GetAsync(request.UserId, ct)
                   ?? throw new NotFoundException("User", request.UserId);

        // Throws if the caller targets themselves, before anything changes.
        // False = already inactive: nothing changed, so no audit row and no save.
        if (!user.Deactivate(currentUser.UserId))
            return;

        audit.Add(new AuditLog(
            currentUser.UserId, AuditAction.UserDeactivated, nameof(AppUser), user.Id,
            fieldName: nameof(AppUser.IsActive), oldValue: "true", newValue: "false"));

        // One save: the status change and its audit row commit or fail together.
        await users.SaveChangesAsync(ct);
    }
}