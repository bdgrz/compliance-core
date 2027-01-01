using System.Security.Claims;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Retention.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Features.AccessControl.Tests;

public sealed class RoleTeamContentOperationTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();

    [Fact]
    public async Task ShouldReplayWithoutAppendingGivenAnExactTeamDefinitionRetryAfterDeletion()
    {
        // Arrange
        await using var host = new Host();
        var teamId = Uuid.CreateVersion4();
        var define = new DefineTeam(TenantId, teamId, "Reviewers");
        Assert.True((await host.SendAsync(define)).IsSuccess);
        Assert.True((await host.SendAsync(new DeleteTeam(TenantId, teamId))).IsSuccess);
        var before = (await host.FactsAsync("rbac-teams")).Count;

        // Act
        var retry = await host.SendAsync(define);

        // Assert
        Assert.True(retry.IsSuccess);
        Assert.Equal(before, (await host.FactsAsync("rbac-teams")).Count);
    }

    [Fact]
    public async Task ShouldConflictGivenTheSameTeamIdentityWithChangedContent()
    {
        // Arrange
        await using var host = new Host();
        var teamId = Uuid.CreateVersion4();
        Assert.True((await host.SendAsync(new DefineTeam(TenantId, teamId, "Reviewers"))).IsSuccess);

        // Act
        var changed = await host.SendAsync(new DefineTeam(TenantId, teamId, "Auditors"));

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, changed.Error?.Kind);
        var defined = Assert.Single((await host.FactsAsync("rbac-teams")).OfType<TeamDefined>());
        Assert.Equal("Reviewers", defined.Name);
    }

    [Fact]
    public async Task ShouldConflictGivenTheSameBuiltInRoleIdentityWithChangedContent()
    {
        // Arrange
        await using var host = new Host();
        var roleId = BuiltInRbac.ViewerRoleId(TenantId);
        Assert.True((await host.SendAsync(new DefineRole(TenantId, roleId, BuiltInRbac.ViewerRoleName),
            RequestActor.System)).IsSuccess);

        // Act
        var replay = await host.SendAsync(new DefineRole(TenantId, roleId, BuiltInRbac.ViewerRoleName),
            RequestActor.System);
        var changed = await host.SendAsync(new DefineRole(TenantId, roleId, "Read only"), RequestActor.System);

        // Assert
        Assert.True(replay.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, changed.Error?.Kind);
        Assert.Single((await host.FactsAsync("rbac-roles")).OfType<RoleDefined>());
    }

    [Fact]
    public async Task ShouldRefuseRoleDefinitionGivenANonSystemActor()
    {
        // Arrange
        await using var host = new Host();

        // Act
        var result = await host.SendAsync(new DefineRole(TenantId, BuiltInRbac.ViewerRoleId(TenantId), "Viewer"));

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
        Assert.Empty(await host.FactsAsync("rbac-roles"));
    }

    [Fact]
    public async Task ShouldConflictGivenTheSameRenameIdentityWithAnotherName()
    {
        // Arrange
        await using var host = new Host();
        var roleId = Uuid.CreateVersion4();
        Assert.True((await host.SendAsync(new DefineRole(TenantId, roleId, BuiltInRbac.ViewerRoleName),
            FixedActor)).IsSuccess);
        var rename = new RenameRole(TenantId, roleId, "Read only", 1);
        Assert.True((await host.SendAsync(rename, FixedActor)).IsSuccess);
        var before = (await host.FactsAsync("rbac-roles")).Count;

        // Act
        var retry = await host.SendAsync(rename, FixedActor);
        var changed = await host.SendAsync(new RenameRole(TenantId, roleId, "Observer", 1), FixedActor);

        // Assert
        Assert.True(retry.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, changed.Error?.Kind);
        Assert.Equal(before, (await host.FactsAsync("rbac-roles")).Count);
    }

    [Fact]
    public async Task ShouldAppendNothingGivenARenameToTheCurrentName()
    {
        // Arrange
        await using var host = new Host();
        var roleId = Uuid.CreateVersion4();
        Assert.True((await host.SendAsync(new DefineRole(TenantId, roleId, BuiltInRbac.ViewerRoleName),
            FixedActor)).IsSuccess);

        // Act
        var result = await host.SendAsync(
            new RenameRole(TenantId, roleId, BuiltInRbac.ViewerRoleName, 1), FixedActor);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Single(await host.FactsAsync("rbac-roles"));
    }

    [Fact]
    public async Task ShouldReplayAnExactRoleDeletionRetryAndAppendNothingGivenASecondDeletion()
    {
        // Arrange
        await using var host = new Host();
        var roleId = Uuid.CreateVersion4();
        await host.SeedAsync(new Role(TenantId, roleId), role => role.Define("Reviewer"));
        var delete = new DeleteRole(TenantId, roleId);
        Assert.True((await host.SendAsync(delete)).IsSuccess);

        // Act
        var retry = await host.SendAsync(delete);
        var second = await host.SendAsync(new DeleteRole(TenantId, roleId));

        // Assert
        Assert.True(retry.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.Single((await host.FactsAsync("rbac-roles")).OfType<RoleDeleted>());
    }

    [Fact]
    public async Task ShouldConflictGivenTheSameDeletionIdentityFromAnotherActor()
    {
        // Arrange
        await using var host = new Host();
        var teamId = Uuid.CreateVersion4();
        await host.SeedAsync(new Team(TenantId, teamId), team => team.Define("Reviewers"));
        var delete = new DeleteTeam(TenantId, teamId);
        Assert.True((await host.SendAsync(delete)).IsSuccess);

        // Act
        var other = await host.SendAsync(delete, RbacManagementServices.Actor());

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, other.Error?.Kind);
        Assert.Single((await host.FactsAsync("rbac-teams")).OfType<TeamDeleted>());
    }

    [Fact]
    public async Task ShouldRefuseDeletionGivenABuiltInTeamAndAnUndefinedTeam()
    {
        // Arrange
        await using var host = new Host();
        await host.SeedAsync(new Team(TenantId, BuiltInRbac.ViewersTeamId(TenantId)),
            team => team.Define(BuiltInRbac.ViewersTeamName));

        // Act
        var builtIn = await host.SendAsync(new DeleteTeam(TenantId,
            BuiltInRbac.ViewersTeamId(TenantId)));
        var undefined = await host.SendAsync(new DeleteTeam(TenantId, Uuid.CreateVersion4()));

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, builtIn.Error?.Kind);
        Assert.Equal(RequestErrorKind.NotFound, undefined.Error?.Kind);
    }

    sealed class Host : IAsyncDisposable
    {
        readonly ServiceProvider _provider = RbacManagementServices.Build(allowed: true, portia => portia
            .AddRequestHandler<DefineTeamHandler>().AddRequestHandler<DeleteTeamHandler>()
            .AddRequestHandler<DefineRoleHandler>().AddRequestHandler<RenameRoleHandler>()
            .AddRequestHandler<DeleteRoleHandler>());
        readonly AsyncServiceScope _scope;

        public Host() => _scope = _provider.CreateAsyncScope();

        public ValueTask<Result> SendAsync(IRequest request, ClaimsPrincipal? actor = null) =>
            _scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(request,
                new RequestDispatchContext(actor ?? FixedActor), CancellationToken.None);

        public Task SeedAsync<T>(T owner, Func<T, Result> operation) where T : Aggregate =>
            RbacManagementServices.SeedAsync(_provider, owner, operation);

        public async Task<List<DomainEvent>> FactsAsync(string area)
        {
            var facts = new List<DomainEvent>();
            await foreach (var record in _scope.ServiceProvider.GetRequiredService<IDomainEventReader>().ReadAsync(
                               EventStreamPattern.ForPattern(TenantId.ToString(), area), EventCursor.Start,
                               CancellationToken.None))
                facts.Add(record.Event);
            return facts;
        }

        public async ValueTask DisposeAsync()
        {
            await _scope.DisposeAsync();
            await _provider.DisposeAsync();
        }
    }

    static readonly ClaimsPrincipal FixedActor = RbacManagementServices.Actor();
}
