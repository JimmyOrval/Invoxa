using Application.Abstractions;
using Application.Features.Users.Commands.ActivateUser;
using Domain.Entities;
using Domain.Enums;
using NSubstitute;

namespace UnitTests.Application;

public class ActivateUserCommandHandlerTests
{
    private readonly IAppUserRepository _users = Substitute.For<IAppUserRepository>();
    private readonly IAuditLogWriter _audit = Substitute.For<IAuditLogWriter>();
    private readonly ICurrentUser _current = Substitute.For<ICurrentUser>();
    private readonly Guid _adminId = Guid.NewGuid();
    private readonly AppUser _target = new(Guid.NewGuid(), "uid-target", "Target", UserRole.Accountant);

    public ActivateUserCommandHandlerTests()
    {
        _current.UserId.Returns(_adminId);
        _users.GetAsync(_target.Id, Arg.Any<CancellationToken>()).Returns(_target);
    }

    [Fact]
    public async Task Activating_an_inactive_user_saves_and_audits_and_an_active_one_is_a_no_op()
    {
        var handler = new ActivateUserCommandHandler(_users, _audit, _current);
        _target.Deactivate(_adminId);

        await handler.Handle(new ActivateUserCommand(_target.Id), CancellationToken.None);

        Assert.True(_target.IsActive);
        _audit.Received(1).Add(Arg.Is<AuditLog>(a =>
            a.Action == AuditAction.UserActivated && a.EntityId == _target.Id
                                                  && a.OldValue == "false" && a.NewValue == "true"));
        await _users.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());

        // second call: already active, nothing more is written
        await handler.Handle(new ActivateUserCommand(_target.Id), CancellationToken.None);

        _audit.ReceivedWithAnyArgs(1).Add(null!);
        await _users.ReceivedWithAnyArgs(1).SaveChangesAsync(CancellationToken.None);
    }
}