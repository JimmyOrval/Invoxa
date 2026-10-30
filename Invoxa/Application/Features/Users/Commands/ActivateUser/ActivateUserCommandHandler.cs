using Application.Abstractions;
using Application.Exceptions;
using Domain.Entities;
using Domain.Enums;
using MediatR;

namespace Application.Features.Users.Commands.ActivateUser;

public sealed class ActivateUserCommandHandler(
    IAppUserRepository users, IAuditLogWriter audit, ICurrentUser currentUser)
    : IRequestHandler<ActivateUserCommand>
{
    public async Task Handle(ActivateUserCommand request, CancellationToken ct)
    {
        var user = await users.GetAsync(request.UserId, ct)
                   ?? throw new NotFoundException("User", request.UserId);

        if (!user.Activate())
            return;

        audit.Add(new AuditLog(
            currentUser.UserId, AuditAction.UserActivated, nameof(AppUser), user.Id,
            fieldName: nameof(AppUser.IsActive), oldValue: "false", newValue: "true"));

        await users.SaveChangesAsync(ct);
    }
}