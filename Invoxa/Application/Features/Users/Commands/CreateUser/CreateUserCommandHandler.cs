using Application.Abstractions;
using Domain.Entities;
using Domain.Exceptions;
using MediatR;

namespace Application.Features.Users.Commands.CreateUser;

public sealed class CreateUserCommandHandler(IAppUserRepository users)
    : IRequestHandler<CreateUserCommand, Guid>
{
    public async Task<Guid> Handle(CreateUserCommand request, CancellationToken ct)
    {
        var uid = request.FirebaseUid.Trim();

        if (await users.ExistsAsync(uid, ct))
            throw new BusinessRuleException("A user with this Firebase UID already exists.");

        // Role is non-null here: ValidationBehavior has already rejected a missing one.
        var user = new AppUser(Guid.NewGuid(), uid, request.DisplayName, request.Role!.Value);

        await users.AddAsync(user, ct);
        await users.SaveChangesAsync(ct);

        return user.Id;
    }
}