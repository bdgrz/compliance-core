using System.Security.Claims;
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Readers;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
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
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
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
using Badger.Features.AccessControl.Events;
using Badger.Features.Applications.Aggregates;
using Badger.Features.Applications.Commands;
using Badger.Features.Applications.Events;
using Badger.Features.Applications.Handlers;
using Badger.Features.Applications.Queries;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Workforce.Events;
namespace Badger.Tests.Features.Applications.Tests;

public sealed class AccessReviewScopeLegacyAndProjectionTests
{
    static readonly DateTimeOffset Now = new(2026, 9, 30, 12, 0, 0, TimeSpan.Zero);
    readonly IImmutableContentStore _content = new FitzKvImmutableContentStore(new InMemoryKvClient());

    [Theory]
    [InlineData("application")]
    [InlineData("actor")]
    [InlineData("content_digest")]
    public async Task ShouldRejectContradictoryScopeBodyGivenNativeDecisionSource(string fault)
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var original = await DecidedAsync(tenant, Uuid.CreateVersion4(), Uuid.CreateVersion4(), 1, "included", Now);
        var changed = fault switch
        {
            "application" => original with { ApplicationId = Uuid.CreateVersion4() },
            "actor" => original with { Operation = original.Operation with { Actor = ActorReference.ForMember(Uuid.CreateVersion4(), "Other") } },
            "content_digest" => original with { Content = original.Content with { Sha256 = new string('f', 64) } },
            _ => original,
        };

        // Act
        var error = await Record.ExceptionAsync(async () => await AccessReviewScopeReader.ReadDecisionAsync(_content, changed, TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<ImmutableContentIntegrityException>(error);
    }

    [Fact]
    public async Task ShouldRecordDecisionGivenLegacyApplicationStreamInstance()
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync(registrantId: Uuid.CreateVersion4());
        var decide = scenario.DecideHandler();
        var get = new GetAccessReviewScopeHandler(scenario.Reader, scenario.Events, scenario.Content,
            TimeProvider.System, RestrictedApplicationVisibilityFixture.Create(scenario.Reader));

        // Act
        var decided = await decide.HandleAsync(scenario.DecideContext(Uuid.CreateVersion4()),
            CancellationToken.None);
        var read = await get.HandleAsync(new RequestContext<GetAccessReviewScope>(
            new GetAccessReviewScope(scenario.TenantId, scenario.ApplicationId,
                scenario.InstanceId, Now.AddDays(1)), Principal(Uuid.CreateVersion4())),
            CancellationToken.None);

        // Assert
        Assert.True(decided.IsSuccess);
        Assert.Equal(1, decided.Value.SystemInstanceRevision);
        Assert.True(read.IsSuccess);
        Assert.Equal("included", read.Value.Status);
    }

    [Fact]
    public async Task ShouldProhibitLegacyRegistrantGivenNoWaiver()
    {
        // Arrange
        var userId = Uuid.CreateVersion4();
        await using var scenario = await Scenario.CreateAsync(registrantId: null, userId);
        var decide = scenario.DecideHandler();

        // Act
        var result = await decide.HandleAsync(scenario.DecideContext(userId),
            CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, Assert.IsType<RequestError>(result.Error).Kind);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldProhibitCorrelatedAccessOwnerGivenIndependentRegistrant(bool legacy)
    {
        // Arrange
        var ownerUserId = Uuid.CreateVersion4();
        await using var scenario = await Scenario.CreateAsync(Uuid.CreateVersion4(),
            accessOwnerUserId: ownerUserId, legacy: legacy);

        // Act
        var result = await scenario.DecideHandler().HandleAsync(
            scenario.DecideContext(ownerUserId), CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, Assert.IsType<RequestError>(result.Error).Kind);
        var recorded = await scenario.ReadDecisionsAsync();
        Assert.Empty(recorded);
    }

    [Fact]
    public async Task ShouldRecordWaivedOwnerDecisionGivenExactScopeWaiver()
    {
        // Arrange
        var ownerUserId = Uuid.CreateVersion4();
        await using var scenario = await Scenario.CreateAsync(Uuid.CreateVersion4(),
            accessOwnerUserId: ownerUserId);
        var waiverId = await scenario.RecordOwnerWaiverAsync(ownerUserId);

        // Act
        var result = await scenario.DecideHandler().HandleAsync(
            scenario.DecideContext(ownerUserId, waiverId), CancellationToken.None);
        var recorded = await scenario.ReadDecisionsAsync();

        // Assert
        Assert.True(result.IsSuccess);
        var decision = Assert.Single(recorded);
        Assert.Equal(waiverId, decision.SeparationOfDutiesWaiverId);
        Assert.Equal(RbacIds.Member(scenario.TenantId, ownerUserId).ToString(), decision.ApprovedBy.Id);
    }

    [Fact]
    public async Task ShouldUseCurrentApplicationOwnerGivenReassignedOwnership()
    {
        // Arrange
        var priorOwner = Uuid.CreateVersion4();
        var currentOwner = Uuid.CreateVersion4();
        await using var scenario = await Scenario.CreateAsync(Uuid.CreateVersion4(),
            accessOwnerUserId: priorOwner);
        var currentPerson = await scenario.RecordPersonAsync(currentOwner);
        await scenario.SetAccessOwnerAsync(currentPerson);

        // Act
        var denied = await scenario.DecideHandler().HandleAsync(
            scenario.DecideContext(currentOwner), CancellationToken.None);
        var allowed = await scenario.DecideHandler().HandleAsync(
            scenario.DecideContext(priorOwner), CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, Assert.IsType<RequestError>(denied.Error).Kind);
        Assert.True(allowed.IsSuccess);
    }

    [Fact]
    public async Task ShouldUseCurrentPersonLinksGivenRelinkedOwnerMembership()
    {
        // Arrange
        var priorMember = Uuid.CreateVersion4();
        var currentMember = Uuid.CreateVersion4();
        await using var scenario = await Scenario.CreateAsync(Uuid.CreateVersion4(),
            accessOwnerUserId: priorMember);
        await scenario.UnlinkOwnerAsync(priorMember);
        await scenario.LinkOwnerAsync(currentMember);

        // Act
        var denied = await scenario.DecideHandler().HandleAsync(
            scenario.DecideContext(currentMember), CancellationToken.None);
        var allowed = await scenario.DecideHandler().HandleAsync(
            scenario.DecideContext(priorMember), CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, Assert.IsType<RequestError>(denied.Error).Kind);
        Assert.True(allowed.IsSuccess);
    }

    [Fact]
    public async Task ShouldRefuseEveryLinkedMemberWithoutFactGivenOwnerWithSeveralLinks()
    {
        // Arrange
        var firstMember = Uuid.CreateVersion4();
        var secondMember = Uuid.CreateVersion4();
        await using var scenario = await Scenario.CreateAsync(Uuid.CreateVersion4(),
            accessOwnerUserId: firstMember);
        await scenario.LinkOwnerAsync(secondMember);

        // Act
        var first = await scenario.DecideHandler().HandleAsync(
            scenario.DecideContext(firstMember), CancellationToken.None);
        var second = await scenario.DecideHandler().HandleAsync(
            scenario.DecideContext(secondMember), CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, Assert.IsType<RequestError>(first.Error).Kind);
        Assert.Equal(RequestErrorKind.Forbidden, Assert.IsType<RequestError>(second.Error).Kind);
        Assert.Empty(await scenario.ReadDecisionsAsync());
    }

    [Fact]
    public async Task ShouldAllowIndependentApprovalGivenOwnerMembershipUnlinked()
    {
        // Arrange
        var userId = Uuid.CreateVersion4();
        await using var scenario = await Scenario.CreateAsync(Uuid.CreateVersion4(),
            accessOwnerUserId: userId);
        await scenario.UnlinkOwnerAsync(userId);

        // Act
        var result = await scenario.DecideHandler().HandleAsync(scenario.DecideContext(userId),
            CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task ShouldIgnoreForeignPersonLinkGivenSamePersonIdOutsideTenant()
    {
        // Arrange
        var userId = Uuid.CreateVersion4();
        await using var scenario = await Scenario.CreateAsync(Uuid.CreateVersion4(),
            accessOwnerUserId: userId, ownerTenantId: Uuid.CreateVersion4());

        // Act
        var result = await scenario.DecideHandler().HandleAsync(scenario.DecideContext(userId),
            CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task ShouldReturnNotFoundGivenLegacyInstanceOfAnotherApplication()
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync(registrantId: Uuid.CreateVersion4());
        var decide = scenario.DecideHandler();
        var context = new Cntryl.Portia.RequestContext<DecideAccessReviewScope>(new DecideAccessReviewScope(
            scenario.TenantId, Uuid.CreateVersion4(), scenario.InstanceId, 1, 0, "included",
            "Production", Now), PersonalHttp(Principal(Uuid.CreateVersion4())));

        // Act
        var result = await decide.HandleAsync(context, CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, Assert.IsType<RequestError>(result.Error).Kind);
    }

    [Fact]
    public async Task ShouldProjectSupersedingHistoryIdempotentlyGivenReplayedDecisions()
    {
        // Arrange
        var directory = new FitzAccessReviewScopeDirectory(new InMemoryKvClient(), _content);
        var tenantId = Uuid.CreateVersion4();
        var applicationId = Uuid.CreateVersion4();
        var instanceId = Uuid.CreateVersion4();
        var first = await DecidedAsync(tenantId, applicationId, instanceId, 1, "included", Now);
        var second = await DecidedAsync(tenantId, applicationId, instanceId, 2, "excluded", Now.AddDays(10));

        // Act
        await ProjectAsync(directory, tenantId, first, second, first, second);
        var record = await directory.GetAsync(tenantId, instanceId, TestContext.Current.CancellationToken);
        var alien = await directory.GetAsync(Uuid.CreateVersion4(), instanceId, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(record);
        Assert.Equal([1L, 2L], record.Decisions.Select(decision => decision.Sequence));
        Assert.Null(alien);
    }

    [Fact]
    public async Task ShouldRejectOutOfOrderDecisionGivenMissingPredecessor()
    {
        // Arrange
        var directory = new FitzAccessReviewScopeDirectory(new InMemoryKvClient(), _content);
        var tenantId = Uuid.CreateVersion4();
        var gap = await DecidedAsync(tenantId, Uuid.CreateVersion4(), Uuid.CreateVersion4(), 2,
            "included", Now);

        // Act
        var failure = await Record.ExceptionAsync(() => ProjectAsync(directory, tenantId, gap));

        // Assert
        Assert.IsType<InvalidOperationException>(failure);
    }

    [Fact]
    public void ShouldReportEffectiveUpcomingAndOverdueGivenDatedHistory()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var applicationId = Uuid.CreateVersion4();
        var instanceId = Uuid.CreateVersion4();
        var instance = new SystemInstanceView(tenantId, applicationId, instanceId, "AWS",
            "cloud_account", null, "manual", null, [], Uuid.CreateVersion4(), "Registrant", Now);
        var history = new[]
        {
            DecisionView(tenantId, applicationId, instanceId, 1, "included", Now, Now.AddDays(5)),
            DecisionView(tenantId, applicationId, instanceId, 2, "excluded", Now.AddDays(30)),
        };

        // Act
        var before = AccessReviewScopeStatus.Evaluate(instance, history, Now.AddDays(-1));
        var overdue = AccessReviewScopeStatus.Evaluate(instance, history, Now.AddDays(6));
        var later = AccessReviewScopeStatus.Evaluate(instance, history, Now.AddDays(31));

        // Assert
        Assert.Equal("unresolved", before.Status);
        Assert.Equal(1, before.Upcoming?.Sequence);
        Assert.Equal("included", overdue.Status);
        Assert.True(overdue.ReviewOverdue);
        Assert.Equal(2, overdue.Upcoming?.Sequence);
        Assert.Equal("excluded", later.Status);
        Assert.False(later.ReviewOverdue);
        Assert.Null(later.Upcoming);
    }

    static async Task ProjectAsync(FitzAccessReviewScopeDirectory directory, Uuid tenantId,
        params AccessReviewScopeDecided[] events)
    {
        var identity = new CheckpointIdentity(AccessReviewScopeStreams.ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString(),
                "system-instance-access-review-scopes"));
        await using var batch = await directory.BeginAsync(new ProjectionBatchContext(identity,
            ProjectionCheckpoint.Start));
        foreach (var ev in events)
            await directory.ApplyAsync(ev);
        await batch.CommitAsync(ProjectionCheckpoint.Start);
    }

    async Task<AccessReviewScopeDecided> DecidedAsync(Uuid tenantId, Uuid applicationId, Uuid instanceId,
        long sequence, string decision, DateTimeOffset effectiveFrom, DateTimeOffset? reviewBy = null)
    {
        var view = DecisionView(tenantId, applicationId, instanceId, sequence, decision, effectiveFrom, reviewBy);
        var body = await NativeContent.WriteAsync(_content, tenantId, AccessReviewScopeReader.DecisionSchema, view);
        var owner = new SystemInstanceAccessReviewScope(tenantId, instanceId);
        var operation = RootOperation.Provenance(view.DecisionId, nameof(DecideAccessReviewScope), owner.Stream,
            view.ApprovedBy, sequence - 1, new string('d', 64), Now) with
        { FirstOwner = owner.Stream };
        return DomainEventSeed.Attach(new AccessReviewScopeDecided(tenantId, applicationId, instanceId,
            1, view.DecisionId, sequence, effectiveFrom, body, operation, NativeFacts.Ref(), NativeFacts.Ref()),
            instanceId, (ulong)sequence);
    }

    static AccessReviewScopeDecisionView DecisionView(Uuid tenantId, Uuid applicationId, Uuid instanceId,
        long sequence, string decision, DateTimeOffset effectiveFrom, DateTimeOffset? reviewBy = null) =>
        new(tenantId, applicationId, instanceId, 1, Uuid.CreateVersion4(), sequence, decision, "Reason",
            effectiveFrom, reviewBy, ActorReference.ForMember(Uuid.CreateVersion4(), "Lead"), Now, null);

    static RequestDispatchContext PersonalHttp(ClaimsPrincipal actor) => new(actor,
        new HttpInvocation("POST", "/synthetic/scope/decision", "/synthetic/scope/decision", "synthetic"));

    static ClaimsPrincipal Principal(Uuid userId) => new(new ClaimsIdentity(
        [new Claim("iss", "bdgrz"), new Claim("sub", userId.ToString())], "test"));

    sealed class Scenario : IAsyncDisposable
    {
        readonly ServiceProvider _provider;
        readonly AsyncServiceScope _scope;

        Scenario(ServiceProvider provider)
        {
            _provider = provider;
            _scope = provider.CreateAsyncScope();
        }

        public Uuid TenantId { get; } = Uuid.CreateVersion4();
        public Uuid ApplicationId { get; } = Uuid.CreateVersion4();
        public Uuid InstanceId { get; } = Uuid.CreateVersion4();
        public Uuid? AccessOwnerPersonId { get; private set; }
        public IAggregateReader Reader => _scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        public IEventStore Events => _scope.ServiceProvider.GetRequiredService<IEventStore>();
        public IImmutableContentStore Content => _scope.ServiceProvider.GetRequiredService<IImmutableContentStore>();
        public Task<IReadOnlyList<AccessReviewScopeDecisionView>> ReadDecisionsAsync() =>
            AccessReviewScopeReader.ReadAsync(Reader, Events, Content, TenantId, ApplicationId, InstanceId);

        /// <summary>Declares a legacy instance; a null registrant means the member of <paramref name="userId"/>.</summary>
        public static async Task<Scenario> CreateAsync(Uuid? registrantId, Uuid? userId = null,
            Uuid? accessOwnerUserId = null, bool legacy = true, Uuid? ownerTenantId = null)
        {
            var services = new ServiceCollection();
            services.AddSingleton<IEventStore>(new InMemoryEventStore());
            services.AddSingleton<IImmutableContentStore>(new FitzKvImmutableContentStore(new InMemoryKvClient()));
            services.AddSingleton(TimeProvider.System);
            services.AddPortia();
            var scenario = new Scenario(services.BuildServiceProvider(
                new ServiceProviderOptions { ValidateScopes = true }));
            var actor = registrantId ?? RbacIds.Member(scenario.TenantId, userId!.Value);
            Uuid? ownerPersonId = null;
            if (accessOwnerUserId is { } ownerUserId)
            {
                ownerPersonId = await scenario.RecordPersonAsync(ownerUserId, ownerTenantId);
                scenario.AccessOwnerPersonId = ownerPersonId;
            }
            var stream = new EventStreamAddress(scenario.TenantId.ToString(), "applications",
                scenario.ApplicationId.ToString());
            await scenario.Events.AppendAsync(stream, 0,
            [
                DomainEventSeed.Attach(new ApplicationDeclared(scenario.TenantId,
                    scenario.ApplicationId, "Payroll", "Run payroll", null, actor, "Manager",
                    Now, ApplicationFacts.Application(scenario.TenantId, scenario.ApplicationId), null, AccessOwnerPersonId: ownerPersonId), scenario.ApplicationId, 1),
            ]);
            if (legacy)
                await scenario.Events.AppendAsync(stream, 1,
                [DomainEventSeed.Attach(new SystemInstanceDeclared(scenario.TenantId,
                    scenario.ApplicationId, scenario.InstanceId, 2, "Production", "production",
                    null, "payroll-prod", actor, "Manager", Now), scenario.ApplicationId, 2)]);
            else
                await scenario.Events.AppendAsync(new EventStreamAddress(scenario.TenantId.ToString(),
                        "system-instances", scenario.InstanceId.ToString()), 0,
                [DomainEventSeed.Attach(new SystemInstanceRegistered(scenario.TenantId,
                    scenario.ApplicationId, scenario.InstanceId, 1, "Production", "production",
                    null, "payroll-prod", actor, "Manager", Now, ApplicationFacts.SystemInstance(scenario.TenantId, scenario.InstanceId), null), scenario.InstanceId, 1)]);
            return scenario;
        }

        public async Task<Uuid> RecordPersonAsync(Uuid userId, Uuid? tenantId = null)
        {
            var tenant = tenantId ?? TenantId;
            var personId = Uuid.CreateVersion4();
            var actor = ActorReference.ForMember(Uuid.CreateVersion4(), "Manager");
            await Events.AppendAsync(new EventStreamAddress(tenant.ToString(), "people",
                personId.ToString()), 0,
            [
                DomainEventSeed.Attach(new PersonRecorded(tenant, personId, "Access owner",
                    "owner@example.test", actor, Now), personId, 1),
            ]);
            await PersonLinkProcess.LinkAsync(Events, tenant, personId, userId, TestContext.Current.CancellationToken);
            return personId;
        }

        public async Task SetAccessOwnerAsync(Uuid personId)
        {
            var application = await Reader.HydrateAsync(new DeclaredApplication(TenantId, ApplicationId));
            var revision = application.Revision + 1;
            await Events.AppendAsync(new EventStreamAddress(TenantId.ToString(), "applications",
                ApplicationId.ToString()), (ulong)(revision - 1),
            [DomainEventSeed.Attach(new ApplicationRevised(TenantId, ApplicationId, revision,
                "Payroll", "Run payroll", null, Uuid.CreateVersion4(), "Manager", Now, ApplicationFacts.Application(TenantId, ApplicationId), null,
                AccessOwnerPersonId: personId), ApplicationId, (ulong)revision)]);
        }

        public Task LinkOwnerAsync(Uuid userId) => PersonLinkProcess.LinkAsync(Events, TenantId,
            AccessOwnerPersonId!.Value, userId, TestContext.Current.CancellationToken);

        public Task UnlinkOwnerAsync(Uuid userId) => PersonLinkProcess.UnlinkAsync(Events, TenantId,
            AccessOwnerPersonId!.Value, userId, TestContext.Current.CancellationToken);

        public async Task<Uuid> RecordOwnerWaiverAsync(Uuid userId)
        {
            var waiverId = Uuid.CreateVersion4();
            var scope = new SeparationOfDutiesWaiverScope(
                SeparationOfDutiesRecordTypes.SystemInstanceAccessReviewScope,
                InstanceId, InstanceId, 1, SeparationOfDutiesActions.Approve);
            await Events.AppendAsync(new EventStreamAddress(TenantId.ToString(),
                "separation-of-duties-waivers", waiverId.ToString()), 0,
            [
                DomainEventSeed.Attach(new SeparationOfDutiesWaiverRecorded(TenantId, waiverId,
                    scope, RbacIds.Member(TenantId, userId), Uuid.CreateVersion4(), "Admin",
                    "Small team", Now.AddDays(-1), Now.AddDays(1)), waiverId, 1),
                DomainEventSeed.Attach(new SeparationOfDutiesWaiverApproved(TenantId, waiverId,
                    Uuid.CreateVersion4(), "Second admin", Now), waiverId, 2),
            ]);
            return waiverId;
        }

        public DecideAccessReviewScopeHandler DecideHandler() => new(
            new NativeOperationExecutor(Reader, _scope.ServiceProvider.GetRequiredService<IAggregateExecutor>(), Content),
            Reader, Events, Content, new FixedClock());

        public Cntryl.Portia.RequestContext<DecideAccessReviewScope> DecideContext(Uuid userId, Uuid? waiverId = null) => new(
            new DecideAccessReviewScope(TenantId, ApplicationId, InstanceId, 1, 0, "included",
                "Production data", Now, SeparationOfDutiesWaiverId: waiverId), PersonalHttp(Principal(userId)));

        public async ValueTask DisposeAsync()
        {
            await _scope.DisposeAsync();
            await _provider.DisposeAsync();
        }
    }

    sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
