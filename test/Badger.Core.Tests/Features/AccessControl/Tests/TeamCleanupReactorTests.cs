using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.Applications.Models;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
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
using Badger.Features.AccessControl.Reactors;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Features.AccessControl.Tests;

public sealed class TeamCleanupReactorTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid TeamId = Uuid.CreateVersion4();

    [Fact]
    public async Task ShouldRemoveEveryMemberGivenDeletedTeamAndNoProjection()
    {
        // Arrange
        await using var provider = Build();
        var members = Enumerable.Range(0, 205).Select(static _ => Uuid.CreateVersion4()).ToArray();
        foreach (var member in members)
            await AssignAsync(provider, member, Uuid.CreateVersion4());
        await DefineAndDeleteAsync(provider);

        // Act
        await CleanupReactorHost.RunAsync(provider, TenantId, EventStreamPattern.ForTenant("rbac-teams"), Create);

        // Assert
        foreach (var member in members)
            Assert.False((await CleanupReactorHost.ReadAsync(provider,
                new TeamMember(TenantId, TeamId, member))).IsAssigned);
    }

    [Fact]
    public async Task ShouldBindEachRemovalToTheProvedEpisodeGivenLiveAssignment()
    {
        // Arrange
        await using var provider = Build();
        var member = Uuid.CreateVersion4();
        var episode = Uuid.CreateVersion4();
        await AssignAsync(provider, member, episode);
        await DefineAndDeleteAsync(provider);
        var scenario = new ReactorScenario(new TenantId(TenantId.ToString())).Given(await DeletedFactAsync(provider))
            .RespondTo<RemoveTeamMember, AdministratorTransitionResponse>(Result<AdministratorTransitionResponse>.Success(
                new AdministratorTransitionResponse(Uuid.CreateVersion4(), AdministratorTransitionResponseState.Completed,
                    null, DateTimeOffset.UnixEpoch)));

        // Act
        await RunWithRecordingBusAsync(provider, scenario);

        // Assert
        var owner = await CleanupReactorHost.ReadAsync(provider, new TeamMember(TenantId, TeamId, member));
        var removal = Assert.IsType<RemoveTeamMember>(Assert.Single(scenario.SentRequests));
        Assert.Equal(TenantId, removal.TenantId);
        Assert.Equal(TeamId, removal.TeamId);
        Assert.Equal(member, removal.MemberId);
        Assert.Equal(episode, removal.MemberEpisodeId);
        Assert.Equal((long)owner.AssignmentRevision, removal.ExpectedAssignmentRevision);
        Assert.Equal((long)owner.AssignmentGeneration, removal.ExpectedAssignmentGeneration);
    }

    [Fact]
    public async Task ShouldReuseRemovalOperationIdsGivenReplayedTeamDeletion()
    {
        // Arrange
        await using var provider = Build();
        await AssignAsync(provider, Uuid.CreateVersion4(), Uuid.CreateVersion4());
        await AssignAsync(provider, Uuid.CreateVersion4(), Uuid.CreateVersion4());
        await DefineAndDeleteAsync(provider);
        var trigger = await DeletedFactAsync(provider);
        var first = new ReactorScenario(new TenantId(TenantId.ToString())).Given(trigger)
            .RespondTo<RemoveTeamMember, AdministratorTransitionResponse>(Result<AdministratorTransitionResponse>.Success(
                new AdministratorTransitionResponse(Uuid.CreateVersion4(), AdministratorTransitionResponseState.Completed,
                    null, DateTimeOffset.UnixEpoch)));
        var replay = new ReactorScenario(new TenantId(TenantId.ToString())).Given(trigger)
            .RespondTo<RemoveTeamMember, AdministratorTransitionResponse>(Result<AdministratorTransitionResponse>.Success(
                new AdministratorTransitionResponse(Uuid.CreateVersion4(), AdministratorTransitionResponseState.Completed,
                    null, DateTimeOffset.UnixEpoch)));

        // Act
        await RunWithRecordingBusAsync(provider, first);
        await RunWithRecordingBusAsync(provider, replay);

        // Assert
        var removals = first.SentRequests.OfType<RemoveTeamMember>().ToArray();
        var replayed = replay.SentRequests.OfType<RemoveTeamMember>().ToArray();
        Assert.Equal(2, removals.Length);
        Assert.Equal(removals, replayed);
        Assert.NotEqual(removals[0].OperationId, removals[1].OperationId);
    }

    [Fact]
    public async Task ShouldDispatchNothingGivenAnAlreadyEmptyTeam()
    {
        // Arrange
        await using var provider = Build();
        var member = Uuid.CreateVersion4();
        await AssignAsync(provider, member, Uuid.CreateVersion4());
        await CleanupReactorHost.SeedAsync(provider, new TeamMember(TenantId, TeamId, member), owner => owner.Remove());
        await DefineAndDeleteAsync(provider);
        var scenario = new ReactorScenario(new TenantId(TenantId.ToString())).Given(await DeletedFactAsync(provider));

        // Act
        await RunWithRecordingBusAsync(provider, scenario);

        // Assert
        Assert.Empty(scenario.SentRequests);
    }

    [Fact]
    public async Task ShouldIgnoreAssignmentsGivenOtherTeams()
    {
        // Arrange
        await using var provider = Build();
        var otherTeam = Uuid.CreateVersion4();
        var member = Uuid.CreateVersion4();
        await CleanupReactorHost.SeedAsync(provider,
            new TeamMember(TenantId, otherTeam, member), owner => owner.Assign(Uuid.CreateVersion4()));
        await DefineAndDeleteAsync(provider);

        // Act
        await CleanupReactorHost.RunAsync(provider, TenantId, EventStreamPattern.ForTenant("rbac-teams"), Create);

        // Assert
        Assert.True((await CleanupReactorHost.ReadAsync(provider, new TeamMember(TenantId, otherTeam, member))).IsAssigned);
    }

    [Fact]
    public async Task ShouldKeepTheNewerAssignmentEpisodeGivenReassignmentAfterTheScan()
    {
        // Arrange
        var store = new ScanHookEventStore();
        await using var provider = Build(store);
        var member = Uuid.CreateVersion4();
        var older = Uuid.CreateVersion4();
        var newer = Uuid.CreateVersion4();
        await AssignAsync(provider, member, older);
        await DefineAndDeleteAsync(provider);
        store.AfterNextScan(EventStreamPattern.ForPattern(TenantId.ToString(), "rbac-team-members"), async () =>
        {
            await CleanupReactorHost.SeedAsync(provider, new TeamMember(TenantId, TeamId, member), owner => owner.Remove());
            await AssignAsync(provider, member, newer);
        });

        // Act
        await CleanupReactorHost.RunAsync(provider, TenantId, EventStreamPattern.ForTenant("rbac-teams"), Create);

        // Assert
        var current = await CleanupReactorHost.ReadAsync(provider, new TeamMember(TenantId, TeamId, member));
        Assert.True(current.IsAssigned);
        Assert.Equal(newer, current.MembershipEpisodeId);
    }

    static TeamCleanupReactor Create(IRequestBus bus, IDomainEventReader events, IAggregateReader reader) =>
        new(bus, events, reader);

    static ServiceProvider Build(IEventStore? store = null) => RbacManagementServices.Build(allowed: true,
        portia => portia.AddRequestHandler<RemoveTeamMemberHandler>(), store);

    static Task AssignAsync(IServiceProvider provider, Uuid member, Uuid episode) => CleanupReactorHost.SeedAsync(
        provider, new TeamMember(TenantId, TeamId, member), owner => owner.Assign(episode));

    static async Task DefineAndDeleteAsync(IServiceProvider provider)
    {
        await CleanupReactorHost.SeedAsync(provider, new Team(TenantId, TeamId), team => team.Define("Reviewers"));
        await CleanupReactorHost.SeedAsync(provider, new Team(TenantId, TeamId), team => team.Delete());
    }

    static async Task<TeamDeleted> DeletedFactAsync(IServiceProvider provider)
    {
        var records = new List<DomainEventRecord>();
        await foreach (var record in provider.GetRequiredService<IDomainEventReader>()
                           .ReadAsync(EventStreamPattern.ForPattern(TenantId.ToString(), "rbac-teams"),
                               EventCursor.Start, CancellationToken.None))
            records.Add(record);
        return Assert.Single(records.Select(static record => record.Event).OfType<TeamDeleted>());
    }

    static async Task RunWithRecordingBusAsync(ServiceProvider provider, ReactorScenario scenario)
    {
        await using var scope = provider.CreateAsyncScope();
        await scenario.RunAsync<TeamCleanupReactor>(builder =>
        {
            builder.Services.AddSingleton<IDomainEventReader>(scope.ServiceProvider.GetRequiredService<IDomainEventReader>());
            builder.Services.AddSingleton<IAggregateReader>(scope.ServiceProvider.GetRequiredService<IAggregateReader>());
            builder.AddReactor<TeamCleanupReactor>(nameof(TeamCleanupReactor),
                EventStreamPattern.ForTenant("rbac-teams"));
        });
    }
}
