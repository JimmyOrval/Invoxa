using Application.Abstractions;
using Application.Features.Users.Commands.DeactivateUser;
using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;
using NSubstitute;

namespace UnitTests.Application;

public class DeactivateUserCommandHandlerTests
{
    private readonly IAppUserRepository _users = Substitute.For<IAppUserRepository>();
    private readonly IAuditLogWriter _audit = Substitute.For<IAuditLogWriter>();
    private readonly ICurrentUser _current = Substitute.For<ICurrentUser>();
    private readonly Guid _adminId = Guid.NewGuid();
    private readonly AppUser _target = new(Guid.NewGuid(), "uid-target", "Target", UserRole.Accountant);

    public DeactivateUserCommandHandlerTests()
    {
        _current.UserId.Returns(_adminId);
        _users.GetAsync(_target.Id, Arg.Any<CancellationToken>()).Returns(_target);
    }

    private DeactivateUserCommandHandler Handler() => new(_users, _audit, _current);

    [Fact]
    public async Task Deactivating_another_user_saves_and_writes_one_audit_row()
    {
        await Handler().Handle(new DeactivateUserCommand(_target.Id), CancellationToken.None);

        Assert.False(_target.IsActive);
        _audit.Received(1).Add(Arg.Is<AuditLog>(a =>
            a.Action == AuditAction.UserDeactivated && a.UserId == _adminId
            && a.EntityType == "AppUser" && a.EntityId == _target.Id
            && a.FieldName == "IsActive" && a.OldValue == "true" && a.NewValue == "false"));
        await _users.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_admin_cannot_deactivate_themselves_and_nothing_changes()
    {
        var self = new AppUser(_adminId, "uid-admin", "Admin", UserRole.Admin);
        _users.GetAsync(_adminId, Arg.Any<CancellationToken>()).Returns(self);

        await Assert.ThrowsAsync<BusinessRuleException>(
            () => Handler().Handle(new DeactivateUserCommand(_adminId), CancellationToken.None));

        Assert.True(self.IsActive);
        _audit.DidNotReceiveWithAnyArgs().Add(null!);
        await _users.DidNotReceiveWithAnyArgs().SaveChangesAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Deactivating_an_already_inactive_user_is_a_no_op()
    {
        _target.Deactivate(_adminId);

        await Handler().Handle(new DeactivateUserCommand(_target.Id), CancellationToken.None);

        _audit.DidNotReceiveWithAnyArgs().Add(null!);
        await _users.DidNotReceiveWithAnyArgs().SaveChangesAsync(CancellationToken.None);
    }
}