using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Tests.Hosting.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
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
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.AccessControl.Reactors;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Tests;
namespace Badger.Tests.Features.AccessControl.Tests;

public sealed class MemberRetirementRecoveryTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid UserId = Uuid.CreateVersion4();
    static readonly Uuid ActorId = Uuid.CreateVersion4();
    static readonly DateTimeOffset Now = new(2026, 10, 23, 1, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldAvoidCleanupCommandGivenAnActiveMembershipWithoutRetirement(bool directGrant)
    {
        // Arrange
        await using var fixture = new Fixture();
        var episode = await fixture.RegisterAsync();
        if (directGrant)
            await fixture.GrantAsync(Uuid.CreateVersion4(), episode);
        else
            await fixture.AssignAsync(Uuid.CreateVersion4(), episode);
        var source = Assert.Single(await fixture.RecordsAsync(directGrant ? "access-grants" : "rbac-team-members"));
        var scenario = new ReactorScenario(new TenantId(TenantId.ToString())).Given(source.Event);
        IReactor reactor = directGrant
            ? new RetiredMemberGrantReactor(TypedReactionBus.For(scenario), fixture.Reader)
            : new RetiredTeamAssignmentReactor(TypedReactionBus.For(scenario), fixture.Reader);

        // Act
        await scenario.RunAsync(reactor, TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(TypedReactionBus.Sent(scenario));
    }

    [Fact]
    public async Task ShouldRecoverAuthorityWithoutCallerRetryGivenACommittedRetirement()
    {
        // Arrange
        await using var fixture = new Fixture();
        var episode = await fixture.RegisterAsync();
        var team = Uuid.CreateVersion4();
        var grant = Uuid.CreateVersion4();
        await fixture.AssignAsync(team, episode);
        await fixture.GrantAsync(grant, episode);
        await fixture.RetireAsync();

        // Act
        await fixture.RunAsync(new MemberRetirementReactor(fixture.Bus));
        var member = await fixture.MemberAsync(episode);
        var removed = Assert.Single((await fixture.RecordsAsync("rbac-team-members"))
            .Select(record => record.Event).OfType<TeamMemberRemoved>());
        var revoked = Assert.Single((await fixture.RecordsAsync("access-grants"))
            .Select(record => record.Event).OfType<AccessGrantRevoked>());

        // Assert
        Assert.True(member.SelectedCleanupCompleted);
        Assert.True(member.IsDeprovisionCleanupComplete);
        Assert.False((await fixture.AssignmentAsync(team)).IsAssigned);
        Assert.True((await fixture.Reader.HydrateAsync(new AccessGrant(TenantId, grant), TestContext.Current.CancellationToken)).IsRevoked);
        Assert.Equal(member.TerminationProof!.EventId, removed.TerminationEventId);
        Assert.Equal(episode, removed.MembershipEpisodeId);
        Assert.Equal(ActorId.ToString(), revoked.RevokedBy.Id);
        Assert.Equal("Original administrator", revoked.RevokedBy.Display);
        Assert.Equal(MemberRetirementEffects.RelationshipId(removed.AssignmentEventId,
            new TeamMember(TenantId, team, RbacIds.Member(TenantId, UserId)).Stream, episode, 0,
                member.TerminationProof.EventId),
            removed.Metadata.CausationId);
        var completed = Assert.Single((await fixture.RecordsAsync("rbac-members"))
            .Select(record => record.Event).OfType<MemberDeprovisionCleanupCompleted>());
        Assert.Equal(completed.CommandId, completed.Metadata.CausationId);
    }

    [Theory]
    [InlineData("TeamMemberRemoved", false)]
    [InlineData("TeamMemberRemoved", true)]
    [InlineData("AccessGrantRevoked", false)]
    [InlineData("AccessGrantRevoked", true)]
    [InlineData("MemberDeprovisionCleanupCompleted", false)]
    [InlineData("MemberDeprovisionCleanupCompleted", true)]
    public async Task ShouldRecoverExactNativeEffectsGivenUnknownAppendOutcome(string eventType, bool committed)
    {
        // Arrange
        var store = new InterruptedStore(eventType, committed);
        await using var fixture = new Fixture(store);
        var episode = await fixture.RegisterAsync();
        var team = Uuid.CreateVersion4();
        var grant = Uuid.CreateVersion4();
        await fixture.AssignAsync(team, episode);
        await fixture.GrantAsync(grant, episode);
        await fixture.RetireAsync();
        store.Armed = true;
        var reactor = new MemberRetirementReactor(fixture.Bus);

        // Act
        var failure = await Assert.ThrowsAsync<ProcessorFailureException>(() => fixture.RunAsync(reactor));
        Assert.IsType<IOException>(failure.InnerException);
        Assert.Null(failure.Error);
        await fixture.RunAsync(reactor);
        await fixture.RunAsync(reactor);
        var member = await fixture.MemberAsync(episode);
        var relationships = await fixture.RecordsAsync("rbac-team-members");
        var grants = await fixture.RecordsAsync("access-grants");
        var members = await fixture.RecordsAsync("rbac-members");

        // Assert
        Assert.True(member.SelectedCleanupCompleted);
        Assert.Single(relationships, record => record.Event is TeamMemberRemoved);
        Assert.Single(grants, record => record.Event is AccessGrantRevoked);
        Assert.Single(members, record => record.Event is MemberDeprovisionCleanupCompleted);
        Assert.False((await fixture.AssignmentAsync(team)).IsAssigned);
    }

    [Fact]
    public async Task ShouldReconcileLateOldFactsGivenANewerMembershipAndCompletedCleanup()
    {
        // Arrange
        await using var fixture = new Fixture();
        var oldEpisode = await fixture.RegisterAsync();
        await fixture.RetireAsync();
        await fixture.RunAsync(new MemberRetirementReactor(fixture.Bus));
        var newEpisode = await fixture.RegisterAsync();
        var currentTeam = Uuid.CreateVersion4();
        var lateTeam = Uuid.CreateVersion4();
        var oldGrant = Uuid.CreateVersion4();
        var currentGrant = Uuid.CreateVersion4();
        await fixture.AssignAsync(currentTeam, newEpisode);
        await fixture.AssignAsync(lateTeam, oldEpisode);
        await fixture.GrantAsync(oldGrant, oldEpisode);
        await fixture.GrantAsync(currentGrant, newEpisode);

        // Act
        await fixture.RunAsync(new RetiredTeamAssignmentReactor(fixture.Bus, fixture.Reader));
        await fixture.RunAsync(new RetiredMemberGrantReactor(fixture.Bus, fixture.Reader));
        var current = await fixture.MemberAsync(newEpisode);

        // Assert
        Assert.True(current.IsRegistered);
        Assert.Equal(newEpisode, current.MembershipEpisodeId);
        Assert.True((await fixture.AssignmentAsync(currentTeam)).IsAssigned);
        Assert.False((await fixture.AssignmentAsync(lateTeam)).IsAssigned);
        Assert.True((await fixture.Reader.HydrateAsync(new AccessGrant(TenantId, oldGrant), TestContext.Current.CancellationToken)).IsRevoked);
        Assert.False((await fixture.Reader.HydrateAsync(new AccessGrant(TenantId, currentGrant), TestContext.Current.CancellationToken)).IsRevoked);
    }

    [Fact]
    public async Task ShouldPreserveLaterAssignmentGivenAnExactOldRelationshipRetry()
    {
        // Arrange
        await using var fixture = new Fixture();
        var episode = await fixture.RegisterAsync();
        var team = Uuid.CreateVersion4();
        await fixture.AssignAsync(team, episode);
        var first = Assert.Single(await fixture.RecordsAsync("rbac-team-members"));
        await fixture.RetireAsync();
        var terminationId = (await fixture.MemberAsync(episode)).TerminationProof!.EventId;
        var request = MemberRetirementEffects.Team(Assert.IsType<TeamMemberAssigned>(first.Event), first.ResourceOffset,
            terminationId);
        Assert.True((await fixture.Bus.SendAsync(request, RequestActor.System, TestContext.Current.CancellationToken)).IsSuccess);
        await fixture.AssignAsync(team, episode);
        var later = await fixture.AssignmentAsync(team);
        var count = (await fixture.RecordsAsync("rbac-team-members")).Count;

        // Act
        var retried = await fixture.Bus.SendAsync(request, RequestActor.System, TestContext.Current.CancellationToken);
        var current = await fixture.AssignmentAsync(team);
        var records = await fixture.RecordsAsync("rbac-team-members");

        // Assert
        Assert.True(retried.IsSuccess);
        Assert.True(current.IsAssigned);
        Assert.Equal(later.AssignmentEventId, current.AssignmentEventId);
        Assert.Equal(count, records.Count);
        var latest = Assert.IsType<TeamMemberAssigned>(records[^1].Event);
        Assert.True((await fixture.Bus.SendAsync(MemberRetirementEffects.Team(latest,
            records[^1].ResourceOffset, terminationId), RequestActor.System, TestContext.Current.CancellationToken)).IsSuccess);
        Assert.False((await fixture.AssignmentAsync(team)).IsAssigned);
    }

    [Fact]
    public async Task ShouldRejectChangedSourceIntentGivenAValidCleanupIdentity()
    {
        // Arrange
        await using var fixture = new Fixture();
        var episode = await fixture.RegisterAsync();
        await fixture.AssignAsync(Uuid.CreateVersion4(), episode);
        var source = Assert.Single(await fixture.RecordsAsync("rbac-team-members"));
        await fixture.RetireAsync();
        var request = MemberRetirementEffects.Team(Assert.IsType<TeamMemberAssigned>(source.Event), source.ResourceOffset,
            (await fixture.MemberAsync(episode)).TerminationProof!.EventId);
        var changes = new[]
        {
            request with { SourcePosition = source.ResourceOffset + 1 },
            request with { MembershipEpisodeId = Uuid.CreateVersion4() },
            request with { TargetId = Uuid.CreateVersion4() },
            request with { SourceEventId = Uuid.CreateVersion4() },
            request with { TerminationEventId = Uuid.CreateVersion4() },
            request with { TenantId = Uuid.CreateVersion4() },
            request with { MemberId = Uuid.CreateVersion4() },
            request with { Kind = RetiredMembershipRelationshipKind.DirectGrant },
        };

        // Act
        foreach (var changed in changes)
        {
            var result = await fixture.Bus.SendAsync(changed, RequestActor.System, TestContext.Current.CancellationToken);
            // Assert
            Assert.False(result.IsSuccess);
        }
        Assert.True((await fixture.AssignmentAsync(request.TargetId)).IsAssigned);
    }

    [Fact]
    public async Task ShouldRejectUserAuthorityGivenAnInternalCleanupCommand()
    {
        // Arrange
        await using var fixture = new Fixture();
        var episode = await fixture.RegisterAsync();
        await fixture.RetireAsync();
        var member = await fixture.MemberAsync(episode);
        var request = MemberRetirementEffects.Complete(member.TerminationProof!);

        // Act
        var result = await fixture.Bus.SendAsync(request, RequestActor.Anonymous, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Forbidden, result.Error!.Kind);
        Assert.False((await fixture.MemberAsync(episode)).SelectedCleanupCompleted);
    }

    [Fact]
    public async Task ShouldRecoverWithoutOpeningANewEpisodeGivenAnUnknownCoverageCheckpointOutcome()
    {
        // Arrange
        var cuts = new InterruptedCoverageStore();
        await using var fixture = new Fixture(cuts: cuts);
        var episode = await fixture.RegisterAsync();
        await fixture.AssignAsync(Uuid.CreateVersion4(), episode);
        await fixture.RetireAsync();
        var reactor = new MemberRetirementReactor(fixture.Bus);

        // Act
        var failure = await Assert.ThrowsAsync<ProcessorFailureException>(() => fixture.RunAsync(reactor));
        Assert.IsType<IOException>(failure.InnerException);
        Assert.Null(failure.Error);
        var interrupted = await fixture.MemberAsync(episode);
        var admission = interrupted.Register();
        await fixture.RunAsync(reactor);

        // Assert
        Assert.False(admission.IsSuccess);
        Assert.False(interrupted.SelectedCleanupCompleted);
        Assert.True((await fixture.MemberAsync(episode)).SelectedCleanupCompleted);
        Assert.Single(await fixture.RecordsAsync("rbac-team-members"), record => record.Event is TeamMemberRemoved);
    }

    [Fact]
    public async Task ShouldReconcileAnAssignmentBeyondTheSavedCutGivenItCommitsDuringDiscovery()
    {
        // Arrange
        var store = new AppendAfterSnapshotStore();
        await using var fixture = new Fixture(store);
        var episode = await fixture.RegisterAsync();
        await fixture.RetireAsync();
        var lateTeam = Uuid.CreateVersion4();
        store.AppendAfterSnapshot = () => fixture.AssignAsync(lateTeam, episode);

        // Act
        await fixture.RunAsync(new MemberRetirementReactor(fixture.Bus));
        var pending = await fixture.AssignmentAsync(lateTeam);
        await fixture.RunAsync(new RetiredTeamAssignmentReactor(fixture.Bus, fixture.Reader));

        // Assert
        Assert.True(pending.IsAssigned);
        Assert.True((await fixture.MemberAsync(episode)).SelectedCleanupCompleted);
        Assert.False((await fixture.AssignmentAsync(lateTeam)).IsAssigned);
    }

    [Fact]
    public async Task ShouldRejectForgedProofAndPreserveNativeProvenanceGivenConcreteSerialization()
    {
        // Arrange
        await using var fixture = new Fixture();
        await using var serializers = EventPersistenceFrameTests.Compose();
        var serializer = serializers.GetRequiredService<IDomainEventSerializer>();
        var episode = await fixture.RegisterAsync();
        await fixture.RetireAsync();
        await fixture.RunAsync(new MemberRetirementReactor(fixture.Bus));
        var original = await fixture.MemberAsync(episode);
        var restored = (await fixture.RecordsAsync("rbac-members"))
            .Select(record => serializer.Deserialize(serializer.Serialize(record.Event))).ToArray();
        var owner = new Member(TenantId, UserId, episode);
        var scenario = new AggregateScenario<Member>(owner).Given(restored);
        var proof = Assert.IsType<MembershipTerminationProof>(owner.TerminationProof);

        // Act
        var altered = owner.CompleteDeprovisionCleanup(proof with { Sha256 = new string('0', 64) },
            MemberRetirementEffects.Complete(proof).CommandId, Now);
        var exact = owner.CompleteDeprovisionCleanup(proof, MemberRetirementEffects.Complete(proof).CommandId,
            Now.AddHours(1));

        // Assert
        Assert.Equal(original.TerminationProof, proof);
        Assert.False(altered.IsSuccess);
        Assert.True(exact.IsSuccess);
        Assert.Empty(scenario.PendingEvents);
    }

    [Fact]
    public async Task ShouldRetryWithoutRemovalGivenSourceRelationshipHasNoAvailableMembershipAuthority()
    {
        // Arrange
        await using var fixture = new Fixture();
        var episode = Uuid.CreateVersion4();
        var team = Uuid.CreateVersion4();
        await fixture.AssignAsync(team, episode);
        var record = Assert.Single(await fixture.RecordsAsync("rbac-team-members"));
        var request = MemberRetirementEffects.Team(Assert.IsType<TeamMemberAssigned>(record.Event), record.ResourceOffset,
            Uuid.CreateVersion4());

        // Act
        var result = await fixture.Bus.SendAsync(request, RequestActor.System, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.True(result.Error!.IsTransient);
        Assert.True((await fixture.AssignmentAsync(team)).IsAssigned);
        Assert.Single(await fixture.RecordsAsync("rbac-team-members"));
    }

    [Fact]
    public async Task ShouldRetryWithoutReleaseGivenAProvenReceivingAssignmentIsUnavailable()
    {
        // Arrange
        await using var fixture = new Fixture();
        var episode = await fixture.RegisterAsync();
        await fixture.RetireAsync();
        var proof = (await fixture.MemberAsync(episode)).TerminationProof!;
        var owner = new TeamMember(TenantId, Uuid.CreateVersion4(), proof.MemberId);
        var scenario = new AggregateScenario<TeamMember>(owner);

        // Act
        var result = owner.RemoveForRetirement(proof, Uuid.CreateVersion4(), Uuid.CreateVersion4(), DateTimeOffset.UnixEpoch);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.True(result.Error!.IsTransient);
        Assert.Empty(scenario.PendingEvents);
        Assert.False((await fixture.MemberAsync(episode)).SelectedCleanupCompleted);
    }

    [Fact]
    public async Task ShouldCleanEverySourceRelationshipGivenMoreThanOneThousandUnprojectedAssignments()
    {
        // Arrange
        await using var fixture = new Fixture();
        var episode = await fixture.RegisterAsync();
        for (var index = 0; index < 1001; index++)
            await fixture.AssignAsync(Uuid.CreateVersion4(), episode);
        await fixture.RetireAsync();

        // Act
        await fixture.RunAsync(new MemberRetirementReactor(fixture.Bus));
        var records = await fixture.RecordsAsync("rbac-team-members");

        // Assert
        Assert.Equal(1001, records.Count(record => record.Event is TeamMemberRemoved));
        Assert.True((await fixture.MemberAsync(episode)).SelectedCleanupCompleted);
    }

    sealed class Fixture : IAsyncDisposable
    {
        readonly ServiceProvider _provider;
        readonly AsyncServiceScope _scope;
        public Fixture(IEventStore? store = null, IProjectionCheckpointStore? cuts = null)
        {
            Store = store ?? new InMemoryEventStore();
            Cuts = cuts ?? new InMemoryProjectionCheckpointStore();
            var services = new ServiceCollection();
            services.AddSingleton(Store);
            services.AddSingleton<IDomainEventReader>(Store);
            services.AddSingleton(Cuts);
            services.AddSingleton(TimeProvider.System);
            services.AddScoped<MemberAuthorityCleanup>();
            services.AddPortia().AddRequestHandler<CompleteMemberRetirementHandler>()
                .AddRequestHandler<CleanupRetiredMembershipRelationshipHandler>()
                .AddRequestAuthorizer<MembershipRetirementAuthorizer>();
            _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            _scope = _provider.CreateAsyncScope();
            Reader = _scope.ServiceProvider.GetRequiredService<IAggregateReader>();
            Bus = _scope.ServiceProvider.GetRequiredService<IRequestBus>();
        }
        public IEventStore Store { get; }
        public IProjectionCheckpointStore Cuts { get; }
        public IAggregateReader Reader { get; }
        public IRequestBus Bus { get; }
        public ValueTask<Member> MemberAsync(Uuid episode) => Reader.HydrateAsync(new Member(TenantId, UserId, episode), TestContext.Current.CancellationToken);
        public ValueTask<TeamMember> AssignmentAsync(Uuid team) => Reader.HydrateAsync(new TeamMember(TenantId, team,
            RbacIds.Member(TenantId, UserId)), TestContext.Current.CancellationToken);
        public async Task<Uuid> RegisterAsync()
        {
            await SeedAsync(new Member(TenantId, UserId), member => member.Register());
            return (await Reader.HydrateAsync(new Member(TenantId, UserId), TestContext.Current.CancellationToken)).MembershipEpisodeId;
        }
        public Task AssignAsync(Uuid team, Uuid episode) => SeedAsync(new TeamMember(TenantId, team,
            RbacIds.Member(TenantId, UserId)), assignment => assignment.Assign(episode));
        public Task GrantAsync(Uuid grant, Uuid episode) => SeedAsync(new AccessGrant(TenantId, grant),
            current => current.Issue(new AccessGrantTerms(new AccessGrantPrincipal(AccessGrantPrincipalKind.Member,
                RbacIds.Member(TenantId, UserId)), Uuid.CreateVersion4(),
                new AccessGrantScope(AccessGrantScopeKind.Organization, TenantId), new AccessGrantSource("manual", "retirement"),
                ActorReference.ForMember(ActorId, "Original administrator"), Now, null), episode));
        public Task RetireAsync() => SeedAsync(new Member(TenantId, UserId),
            member => member.Deprovision(ActorId, "Original administrator", Now, "Membership ended."));
        async Task SeedAsync<T>(T owner, Func<T, Result> operation) where T : Aggregate
        {
            var result = await _scope.ServiceProvider.GetRequiredService<IAggregateExecutor>().ExecuteAsync(owner,
                current => AggregateOutcome.CommitOnSuccess(operation(current)), new RequestDispatchContext(RequestActor.System));
            Assert.True(result.IsSuccess, result.Error?.Message);
        }
        public async Task<List<DomainEventRecord>> RecordsAsync(string area)
        {
            var records = new List<DomainEventRecord>();
            await foreach (var record in Store.ReadAsync(EventStreamPattern.ForPattern(TenantId.ToString(), area),
                               EventCursor.Start, CancellationToken.None))
                records.Add(record);
            return records;
        }
        public async Task RunAsync(IReactor reactor)
        {
            var registration = Assert.Single(_scope.ServiceProvider.GetServices<WorkloadRegistration>(),
                item => item.ComponentType == reactor.GetType());
            var pattern = reactor switch
            {
                MemberRetirementReactor => EventStreamPattern.ForTenant("rbac-members"),
                RetiredTeamAssignmentReactor => EventStreamPattern.ForTenant("rbac-team-members"),
                RetiredMemberGrantReactor => EventStreamPattern.ForTenant("access-grants"),
                _ => throw new InvalidOperationException($"No stream pattern is configured for {reactor.GetType().Name}.")
            };
            var records = new List<DomainEventRecord>();
            await foreach (var record in Store.ReadAsync(pattern, EventCursor.Start, TestContext.Current.CancellationToken))
                records.Add(record);
            var scenario = new ReactorScenario(new TenantId(TenantId.ToString())).GivenRecords(records.ToArray());
            var ct = TestContext.Current.CancellationToken;
            switch (reactor)
            {
                case MemberRetirementReactor memberRetirement:
                    await scenario.RunAsync(memberRetirement, Cuts, registration.Name, pattern, ct);
                    break;
                case RetiredTeamAssignmentReactor teamAssignment:
                    await scenario.RunAsync(teamAssignment, Cuts, registration.Name, pattern, ct);
                    break;
                case RetiredMemberGrantReactor memberGrant:
                    await scenario.RunAsync(memberGrant, Cuts, registration.Name, pattern, ct);
                    break;
            }
        }
        public async ValueTask DisposeAsync()
        {
            await _scope.DisposeAsync();
            await _provider.DisposeAsync();
        }
    }

    sealed class InterruptedStore(string eventType, bool committed) : IEventStore
    {
        readonly InMemoryEventStore _inner = new();
        public bool Armed { get; set; }
        public IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamAddress stream, ulong offset, CancellationToken ct) =>
            _inner.ReadAsync(stream, offset, ct);
        public IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamPattern pattern, EventCursor cursor, CancellationToken ct) =>
            _inner.ReadAsync(pattern, cursor, ct);
        public async ValueTask AppendAsync(EventStreamAddress stream, ulong expectedStreamPosition,
            IReadOnlyList<DomainEvent> events, CancellationToken ct = default)
        {
            if (Armed && events.Any(ev => ev.GetType().Name == eventType))
            {
                Armed = false;
                if (committed)
                    await _inner.AppendAsync(stream, expectedStreamPosition, events, ct);
                throw new IOException("The membership cleanup append outcome is unknown.");
            }
            await _inner.AppendAsync(stream, expectedStreamPosition, events, ct);
        }
    }

    sealed class InterruptedCoverageStore : IProjectionCheckpointStore, IConditionalProjectionCheckpointStore
    {
        readonly InMemoryProjectionCheckpointStore _inner = new();
        bool _failed;
        public ValueTask<ProjectionCheckpoint> LoadAsync(CheckpointIdentity identity, CancellationToken ct = default) =>
            _inner.LoadAsync(identity, ct);
        public async ValueTask SaveAsync(CheckpointIdentity identity, ProjectionCheckpoint checkpoint,
            CancellationToken ct = default)
        {
            await _inner.SaveAsync(identity, checkpoint, ct);
            FailOnce(identity);
        }

        public async ValueTask SaveAsync(CheckpointIdentity identity, ProjectionCheckpoint expected,
            ProjectionCheckpoint checkpoint, CancellationToken ct = default)
        {
            await ((IConditionalProjectionCheckpointStore)_inner).SaveAsync(identity, expected, checkpoint, ct);
            FailOnce(identity);
        }

        void FailOnce(CheckpointIdentity identity)
        {
            if (!_failed && identity.ComponentName.StartsWith("MemberRetirementCoverage:", StringComparison.Ordinal))
            {
                _failed = true;
                throw new IOException("The coverage checkpoint outcome is unknown.");
            }
        }
    }

    sealed class AppendAfterSnapshotStore : IEventStore
    {
        readonly InMemoryEventStore _inner = new();
        public Func<Task>? AppendAfterSnapshot { get; set; }
        public IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamAddress stream, ulong offset, CancellationToken ct) =>
            _inner.ReadAsync(stream, offset, ct);
        public async IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamPattern pattern, EventCursor cursor,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
        {
            await foreach (var record in _inner.ReadAsync(pattern, cursor, ct))
                yield return record;
            if (pattern == EventStreamPattern.ForPattern(TenantId.ToString(), "rbac-team-members") &&
                AppendAfterSnapshot is { } append)
            {
                AppendAfterSnapshot = null;
                await append();
            }
        }
        public ValueTask AppendAsync(EventStreamAddress stream, ulong expectedStreamPosition,
            IReadOnlyList<DomainEvent> events, CancellationToken ct = default) =>
            _inner.AppendAsync(stream, expectedStreamPosition, events, ct);
    }
}
