using System.Security.Claims;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Tests.Features.AccessControl.Tests;
using Cntryl.Portia;

namespace Badger.Tests.Testing;

/// <summary>
///     A current Org Admin whose authority lives outside the host under test, so linking a person adds only
///     Member and Person link facts to that host.
/// </summary>
sealed class LinkAdministrator : IAggregateReader, IMemberAccessReader, IPermissionAuthorizer
{
    readonly Uuid _tenant;
    readonly Uuid _team = Uuid.CreateVersion4();
    readonly Member _member;
    readonly TeamMember _assignment;
    readonly TeamRole _role;

    public LinkAdministrator(Uuid tenant, string affiliation = "client_personnel", bool currentEpisode = true,
        bool roleAssigned = true)
    {
        _tenant = tenant;
        var episode = Uuid.CreateVersion4();
        _member = new Member(tenant, UserId);
        Assert.True(_member.Register(NativeFacts.Root(_member, episode, "RegisterMember", null), NativeFacts.Ref(),
            affiliation, affiliation == "guest" ? new DateOnly(2099, 12, 31) : null,
            affiliation == "guest" ? [Uuid.CreateVersion4()] : null).IsSuccess);
        _assignment = new TeamMember(tenant, _team, _member.Id);
        Assert.True(_assignment.Assign(NativeFacts.Root(_assignment, Uuid.CreateVersion4(), "AssignTeamMember", 0),
            NativeFacts.Ref(), currentEpisode ? episode : Uuid.CreateVersion4(), 0, 0).IsSuccess);
        var assigning = Uuid.CreateVersion4();
        _role = new TeamRole(tenant, _team, BuiltInRbac.TenantAdministrationRoleId(tenant), assigning);
        if (roleAssigned)
            Assert.True(_role.Assign(assigning, 0,
                new ActorAttribution(UserId.ToString(), "bdgrz")).IsSuccess);
    }

    public Uuid UserId { get; } = Uuid.CreateVersion4();
    public bool Allowed { get; init; } = true;
    public ClaimsPrincipal Actor => ProgramManagementServices.Actor(UserId);

    public ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate, CancellationToken ct = default)
        where TAggregate : Aggregate => ValueTask.FromResult(aggregate switch
        {
            Member when aggregate.Stream == _member.Stream => (TAggregate)(Aggregate)_member,
            TeamMember when aggregate.Stream == _assignment.Stream => (TAggregate)(Aggregate)_assignment,
            TeamRole when aggregate.Stream == _role.Stream => (TAggregate)(Aggregate)_role,
            _ => aggregate,
        });

    public ValueTask<IReadOnlyList<MemberAccessEdge>> ReadAsync(Uuid tenantId, Uuid memberId, CancellationToken ct = default) =>
        ValueTask.FromResult<IReadOnlyList<MemberAccessEdge>>(tenantId == _tenant && memberId == _member.Id
            ? [new MemberAccessEdge(_team, BuiltInRbac.TenantAdministrationRoleId(_tenant), [RbacPermissions.TenantRbacManage])]
            : []);

    public ValueTask<bool> IsAllowedAsync(Uuid tenantId, Uuid userId, Uuid memberId, string permission,
        CancellationToken ct = default) => ValueTask.FromResult(Allowed && tenantId == _tenant && userId == UserId &&
            memberId == _member.Id && permission == RbacPermissions.TenantRbacManage);
}
