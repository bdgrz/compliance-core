using Bdgrz.Compliance.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.AccessControl.Services;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.AuditPackages.Rules;
using Bdgrz.Compliance.Features.AuditPopulations.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Processes;
using Bdgrz.Compliance.Features.Content.Contracts;
using Bdgrz.Compliance.Features.ControlMappings.History;
using Bdgrz.Compliance.Features.Controls.Contracts;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.Incidents.Rules;
using Bdgrz.Compliance.Features.NamedRecords.Processes;
using Bdgrz.Compliance.Features.NativeOperations.History;
using Bdgrz.Compliance.Features.NativeOperations.Models;
using Bdgrz.Compliance.Features.Operations.History;
using Bdgrz.Compliance.Features.Operations.Models;
using Bdgrz.Compliance.Features.PolicyDistribution.Models;
using Bdgrz.Compliance.Features.PolicyDistribution.Projections;
using Bdgrz.Compliance.Features.PolicyDistribution.Rules;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Programs.Contracts;
using Bdgrz.Compliance.Features.Programs.Readers;
using Bdgrz.Compliance.Features.Programs.Rules;
using Bdgrz.Compliance.Features.Providers.History;
using Bdgrz.Compliance.Features.Readiness.Models;
using Bdgrz.Compliance.Features.Readiness.Rules;
using Bdgrz.Compliance.Features.Remediation.Processes;
using Bdgrz.Compliance.Features.Responsibilities.Models;
using Bdgrz.Compliance.Features.Retention.Models;
using Bdgrz.Compliance.Features.Risks.Readers;
using Bdgrz.Compliance.Features.SourceFacts.Models;
using Bdgrz.Compliance.Features.SourceFacts.Rules;
using Bdgrz.Compliance.Features.SystemDescription.Projections;
using Bdgrz.Compliance.Features.Tenants.Contracts;
using Bdgrz.Compliance.Features.Tenants.Models;
using Bdgrz.Compliance.Features.Tenants.Processes;
using Bdgrz.Compliance.Features.Workforce.Rules;
using Bdgrz.Compliance.Tests.Features.AccessControl.Tests;
using Bdgrz.Compliance.Tests.Features.AccessReviews.Tests;
using Bdgrz.Compliance.Tests.Features.AdvisorCollaboration.Tests;
using Bdgrz.Compliance.Tests.Features.Applications.Tests;
using Bdgrz.Compliance.Tests.Features.AuditPackages.Tests;
using Bdgrz.Compliance.Tests.Features.AuditPopulations.Tests;
using Bdgrz.Compliance.Tests.Features.AuditorRequests.Tests;
using Bdgrz.Compliance.Tests.Features.Boundaries.Tests;
using Bdgrz.Compliance.Tests.Features.Changes.Tests;
using Bdgrz.Compliance.Tests.Features.Commitments.Tests;
using Bdgrz.Compliance.Tests.Features.ControlMappings.Tests;
using Bdgrz.Compliance.Tests.Features.Controls.Tests;
using Bdgrz.Compliance.Tests.Features.Criteria.Tests;
using Bdgrz.Compliance.Tests.Features.Evaluations.Tests;
using Bdgrz.Compliance.Tests.Features.Evidence.Tests;
using Bdgrz.Compliance.Tests.Features.Examinations.Tests;
using Bdgrz.Compliance.Tests.Features.Exports.Tests;
using Bdgrz.Compliance.Tests.Features.Incidents.Tests;
using Bdgrz.Compliance.Tests.Features.Independence.Tests;
using Bdgrz.Compliance.Tests.Features.MethodologyTemplates.Tests;
using Bdgrz.Compliance.Tests.Features.NativeOperations.Tests;
using Bdgrz.Compliance.Tests.Features.Operations.Tests;
using Bdgrz.Compliance.Tests.Features.Policies.Tests;
using Bdgrz.Compliance.Tests.Features.Programs.Tests;
using Bdgrz.Compliance.Tests.Features.Providers.Tests;
using Bdgrz.Compliance.Tests.Features.Readiness.Tests;
using Bdgrz.Compliance.Tests.Features.Remediation.Tests;
using Bdgrz.Compliance.Tests.Features.Retention.Tests;
using Bdgrz.Compliance.Tests.Features.Risks.Tests;
using Bdgrz.Compliance.Tests.Features.Snapshots.Tests;
using Bdgrz.Compliance.Tests.Features.SourceFacts.Tests;
using Bdgrz.Compliance.Tests.Features.SourceUse.Tests;
using Bdgrz.Compliance.Tests.Features.SystemDescription.Tests;
using Bdgrz.Compliance.Tests.Features.TechnologyInventory.Tests;
using Bdgrz.Compliance.Tests.Features.Tenants.Tests;
using Bdgrz.Compliance.Tests.Features.UserIdentities.Tests;
using Bdgrz.Compliance.Tests.Features.Work.Tests;
using Bdgrz.Compliance.Tests.Features.Workforce.Tests;
using Bdgrz.Compliance;
using Bdgrz.Compliance.Features.AccessControl.Aggregates;
using Bdgrz.Compliance.Features.AccessControl.Authorizers;
using Bdgrz.Compliance.Features.Examinations.Aggregates;
using Bdgrz.Compliance.Features.Incidents.Commands;
using Bdgrz.Compliance.Features.Policies.Models;
using Bdgrz.Compliance.Features.Programs.Models;
using Bdgrz.Compliance.Features.Providers.Aggregates;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
using Bdgrz.Compliance.Features.Tenants.Readers;
using Bdgrz.Compliance.Features.Work.Commands;
using Bdgrz.Compliance.Features.Work.Queries;
using Bdgrz.Compliance.Features.Work.Readers;
using Bdgrz.Compliance.Features.Workforce.Aggregates;
using Bdgrz.Compliance.Tests;
namespace Bdgrz.Compliance.Tests.Features.PolicyDistribution.Tests;

[Collection("Cassie test server")]
[Trait("Category", "CassieIntegration")]
public sealed class PolicyAcknowledgementIndependenceTests
{
    [Theory]
    [InlineData(false, "direct")]
    [InlineData(false, "mcp")]
    [InlineData(true, "direct")]
    [InlineData(true, "mcp")]
    public async Task ShouldDenyPersonalProofGivenNonHttpInvocation(bool proxy, string transport)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        var actor = proxy ? fixture.Source.ManagerUserId : fixture.Source.MemberUserId;
        var person = proxy ? fixture.Source.NonMemberPersonId : fixture.Source.MemberPersonId;
        var before = await fixture.CampaignAsync();

        // Act
        var result = await fixture.AcknowledgeAsync(actor, person, transport);
        var after = await fixture.CampaignAsync();

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
        Assert.Contains("personal HTTP", result.Error!.Message, StringComparison.Ordinal);
        Assert.Equal(before.CommittedStreamPosition, after.CommittedStreamPosition);
        Assert.Null((await fixture.ParticipantAsync(person)).Acknowledgement);
    }

    [Theory]
    [InlineData(false, "client_personnel")]
    [InlineData(true, "client_personnel")]
    [InlineData(true, "guest")]
    public async Task ShouldDenyManagementProxyGivenCanonicalActualAttestHistory(bool closed, string affiliation)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(affiliation: affiliation);
        await AttestAssignmentHistoryFixture.SeedAsync(fixture.Provider, fixture.Source.TenantId,
            fixture.Source.ManagerUserId, closed);
        var before = await fixture.CampaignAsync();

        // Act
        var result = await fixture.AcknowledgeAsync(fixture.Source.ManagerUserId, fixture.Source.NonMemberPersonId);
        var after = await fixture.CampaignAsync();

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
        Assert.Contains(affiliation == "guest" ? "Guest members" : "Attest",
            result.Error!.Message, StringComparison.Ordinal);
        Assert.Equal(before.CommittedStreamPosition, after.CommittedStreamPosition);
        Assert.Null((await fixture.ParticipantAsync(fixture.Source.NonMemberPersonId)).Acknowledgement);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRetainPersonalAcknowledgementGivenActualAttestHistoryAndOnlyReadGrant(bool closed)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        await AttestAssignmentHistoryFixture.SeedAsync(fixture.Provider, fixture.Source.TenantId,
            fixture.Source.MemberUserId, closed);

        // Act
        var result = await fixture.AcknowledgeAsync(fixture.Source.MemberUserId, fixture.Source.MemberPersonId);
        var retained = await fixture.CampaignAsync();

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        var acknowledgement = (await fixture.ParticipantAsync(fixture.Source.MemberPersonId)).Acknowledgement!;
        Assert.False(acknowledgement.RecordedOnBehalf);
        Assert.Equal(RbacIds.Member(fixture.Source.TenantId, fixture.Source.MemberUserId).ToString(), acknowledgement.Recorder.Id);
        Assert.NotNull(retained);
    }

    [Theory]
    [InlineData("none")]
    [InlineData("advisory")]
    [InlineData("other_client")]
    public async Task ShouldRetainAttributedProxyGivenEligibleCurrentManager(string history)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        if (history != "none")
            await AttestAssignmentHistoryFixture.SeedAsync(fixture.Provider,
                history == "other_client" ? Uuid.CreateVersion4() : fixture.Source.TenantId,
                fixture.Source.ManagerUserId, true, history == "advisory" ? "advisory" : "attest");

        // Act
        var result = await fixture.AcknowledgeAsync(fixture.Source.ManagerUserId, fixture.Source.NonMemberPersonId);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        var acknowledgement = (await fixture.ParticipantAsync(fixture.Source.NonMemberPersonId)).Acknowledgement!;
        Assert.True(acknowledgement.RecordedOnBehalf);
        Assert.Equal(fixture.Source.NonMemberPersonId.ToString(), acknowledgement.Performer.Id);
        Assert.Equal(RbacIds.Member(fixture.Source.TenantId, fixture.Source.ManagerUserId).ToString(), acknowledgement.Recorder.Id);
    }

    [Theory]
    [InlineData("permission")]
    [InlineData("audience")]
    [InlineData("personal")]
    public async Task ShouldPreserveExistingDisclosureBoundaryGivenHistoricalAttestActor(string boundary)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        var actor = boundary == "permission" ? fixture.Source.MemberUserId : fixture.Source.ManagerUserId;
        var target = boundary == "personal" ? fixture.Source.MemberPersonId
            : boundary == "audience" ? Uuid.CreateVersion4() : fixture.Source.NonMemberPersonId;
        await AttestAssignmentHistoryFixture.SeedAsync(fixture.Provider, fixture.Source.TenantId, actor);

        // Act
        var result = await fixture.AcknowledgeAsync(actor, target);

        // Assert
        Assert.Equal(boundary == "personal" ? RequestErrorKind.Forbidden : RequestErrorKind.NotFound, result.Error?.Kind);
        Assert.DoesNotContain("Attest", result.Error!.Message, StringComparison.Ordinal);
        if (boundary == "personal")
            Assert.Contains("personally", result.Error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("suspended")]
    [InlineData("firm_staff")]
    public async Task ShouldPreserveOrdinaryMembershipDenialGivenProxyWrite(string membership)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(membership: membership);

        // Act
        var result = await fixture.AcknowledgeAsync(fixture.Source.ManagerUserId, fixture.Source.NonMemberPersonId);

        // Assert
        Assert.Equal(membership == "firm_staff" ? RequestErrorKind.Forbidden : RequestErrorKind.NotFound, result.Error?.Kind);
    }

    [Fact]
    public async Task ShouldPreserveCapturedCorrelationGivenLaterDurableRelinking()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        await AttestAssignmentHistoryFixture.SeedAsync(fixture.Provider, fixture.Source.TenantId, fixture.Source.MemberUserId);
        await using var scope = fixture.Provider.CreateAsyncScope();
        var guard = scope.ServiceProvider.GetRequiredService<PolicyAcknowledgementRecorderGuard>();
        var captured = await guard.CaptureAsync(fixture.Source.TenantId, fixture.Source.MemberPersonId);
        await ProgramManagementServices.SeedAsync(fixture.Provider,
            new PersonRules(fixture.Source.TenantId, fixture.Source.MemberPersonId), person =>
            {
                Assert.Null(person.CorrelateMembership(captured.Revision, null,
                    ActorReference.ForSystemProcess("synthetic-person-source", "Synthetic source"), DateTimeOffset.UtcNow));
                return Result.Success;
            });

        // Act
        var original = await guard.EvaluateCapturedAsync(fixture.Source.TenantId, fixture.Source.MemberUserId, captured);
        var current = await guard.EvaluateAsync(fixture.Source.TenantId, fixture.Source.MemberUserId, fixture.Source.MemberPersonId);

        // Assert
        Assert.True(original.IsSelf);
        Assert.Equal(fixture.Source.MemberUserId, original.Person.CorrelatedUserId);
        Assert.False(current.IsSelf);
        Assert.False(current.CanRecordProxy);
        Assert.Null(current.Person.CorrelatedUserId);
        Assert.True(current.Person.CommittedStreamPosition > original.Person.CommittedStreamPosition);
    }

    [Fact]
    public async Task ShouldRefuseCapturedEligibilityGivenAnotherTenantsSnapshot()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        await using var scope = fixture.Provider.CreateAsyncScope();
        var guard = scope.ServiceProvider.GetRequiredService<PolicyAcknowledgementRecorderGuard>();
        var snapshot = await guard.CaptureAsync(fixture.Source.TenantId, fixture.Source.MemberPersonId);

        // Act
        var result = await guard.EvaluateCapturedAsync(Uuid.CreateVersion4(), fixture.Source.MemberUserId, snapshot);

        // Assert
        Assert.False(result.IsSelf);
        Assert.False(result.CanRecordProxy);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldReconcileProxyQueueGivenActualSourceDenialAfterAttestHistory(bool revoked)
    {
        // Arrange
        await using (var ordinary = await Fixture.CreateAsync())
        {
            var accepted = await ordinary.AcknowledgeAsync(ordinary.Source.ManagerUserId,
                ordinary.Source.NonMemberPersonId);
            Assert.True(accepted.IsSuccess, accepted.Error?.Message);
        }
        await using var fixture = await Fixture.CreateAsync();
        foreach (var user in new[] { fixture.Source.ManagerUserId, fixture.Source.MemberUserId })
            await ProgramManagementServices.SeedAsync(fixture.Provider, new Member(fixture.Source.TenantId, user),
                member => member.Register());
        await CatchUpWorkAsync(fixture.Provider, fixture.Source.TenantId);
        RequestScenario Scenario() => RequestScenario.For(fixture.Provider)
            .GivenActor(ProgramManagementServices.Actor(fixture.Source.ManagerUserId));
        var before = await Scenario().When(new ListWork(fixture.Source.TenantId, fixture.Source.ProgramId, "mine"))
            .ExpectSuccess();
        var item = Assert.Single(before.Value.Items);
        Assert.Equal("record_acknowledgement", item.NextAction);
        await AttestAssignmentHistoryFixture.SeedAsync(fixture.Provider, fixture.Source.TenantId,
            fixture.Source.ManagerUserId, revoked);
        await CatchUpWorkAsync(fixture.Provider, fixture.Source.TenantId);

        // Act
        var denied = await fixture.AcknowledgeAsync(fixture.Source.ManagerUserId, fixture.Source.NonMemberPersonId);
        var after = await Scenario().When(new ListWork(fixture.Source.TenantId, fixture.Source.ProgramId, "mine"))
            .ExpectSuccess();
        var oversight = await Scenario().When(new GetWorkItem(fixture.Source.TenantId,
            fixture.Source.ProgramId, item.WorkItemId)).ExpectSuccess();
        await Scenario().When(new AssignWorkItem(Uuid.CreateVersion4(), fixture.Source.TenantId, fixture.Source.ProgramId,
            item.WorkItemId, 0, RbacIds.Member(fixture.Source.TenantId, fixture.Source.ManagerUserId)))
            .ExpectFailure(RequestErrorKind.Forbidden);
        await Scenario().When(new DelegateWorkItem(Uuid.CreateVersion4(), fixture.Source.TenantId, fixture.Source.ProgramId,
            item.WorkItemId, 0, RbacIds.Member(fixture.Source.TenantId, fixture.Source.MemberUserId), "Reconcile source eligibility."))
            .ExpectFailure(RequestErrorKind.Forbidden);

        // Assert
        Assert.Null(oversight.Value.Item.AssigneeMemberId);
        Assert.Equal(RequestErrorKind.Forbidden, denied.Error?.Kind);
        Assert.Contains("Attest", denied.Error!.Message, StringComparison.Ordinal);
        Assert.Empty(after.Value.Items);
        Assert.Equal(0, after.Value.Counts.Total);
    }

    [Theory]
    [InlineData("none")]
    [InlineData("advisory")]
    [InlineData("other_client")]
    public async Task ShouldCompleteGenuineProxyWorkGivenSourceEligibleManager(string history)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        await ProgramManagementServices.SeedAsync(fixture.Provider,
            new Member(fixture.Source.TenantId, fixture.Source.ManagerUserId), member => member.Register());
        if (history != "none")
            await AttestAssignmentHistoryFixture.SeedAsync(fixture.Provider,
                history == "other_client" ? Uuid.CreateVersion4() : fixture.Source.TenantId,
                fixture.Source.ManagerUserId, true, history == "advisory" ? "advisory" : "attest");
        await CatchUpWorkAsync(fixture.Provider, fixture.Source.TenantId);
        RequestScenario Scenario() => RequestScenario.For(fixture.Provider)
            .GivenActor(ProgramManagementServices.Actor(fixture.Source.ManagerUserId));
        var before = await Scenario().When(new ListWork(fixture.Source.TenantId,
            fixture.Source.ProgramId, "mine")).ExpectSuccess();
        var item = Assert.Single(before.Value.Items);

        // Act
        var assignment = await Scenario().When(new AssignWorkItem(Uuid.CreateVersion4(), fixture.Source.TenantId,
            fixture.Source.ProgramId, item.WorkItemId, 0,
            RbacIds.Member(fixture.Source.TenantId, fixture.Source.ManagerUserId))).ExpectFailure(RequestErrorKind.Conflict);
        var recorded = await fixture.AcknowledgeAsync(fixture.Source.ManagerUserId, fixture.Source.NonMemberPersonId);
        await CatchUpWorkAsync(fixture.Provider, fixture.Source.TenantId);
        var after = await Scenario().When(new ListWork(fixture.Source.TenantId,
            fixture.Source.ProgramId, "mine")).ExpectSuccess();

        // Assert
        Assert.Contains("already assigned", assignment.Error!.Message, StringComparison.Ordinal);
        Assert.True(recorded.IsSuccess, recorded.Error?.Message);
        Assert.True((await fixture.ParticipantAsync(fixture.Source.NonMemberPersonId)).Acknowledgement!.RecordedOnBehalf);
        Assert.Empty(after.Value.Items);
        Assert.Equal(0, after.Value.Counts.Total);
    }

    [Fact]
    public async Task ShouldPreserveGenuinePersonalQueueGivenAttestHistoryAndReadOnlyAuthority()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        await ProgramManagementServices.SeedAsync(fixture.Provider,
            new Member(fixture.Source.TenantId, fixture.Source.MemberUserId), member => member.Register());
        await AttestAssignmentHistoryFixture.SeedAsync(fixture.Provider, fixture.Source.TenantId,
            fixture.Source.MemberUserId, revoked: true);
        await CatchUpWorkAsync(fixture.Provider, fixture.Source.TenantId);
        RequestScenario Scenario() => RequestScenario.For(fixture.Provider)
            .GivenActor(ProgramManagementServices.Actor(fixture.Source.MemberUserId));
        var before = await Scenario().When(new ListWork(fixture.Source.TenantId,
            fixture.Source.ProgramId, "mine")).ExpectSuccess();
        var item = Assert.Single(before.Value.Items);

        // Act
        await Scenario().When(new GetWorkItem(fixture.Source.TenantId,
            fixture.Source.ProgramId, item.WorkItemId)).ExpectSuccess();
        var claim = await Scenario().When(new ClaimWorkItem(Uuid.CreateVersion4(), fixture.Source.TenantId,
            fixture.Source.ProgramId, item.WorkItemId, 0)).ExpectFailure(RequestErrorKind.Validation);
        var recorded = await fixture.AcknowledgeAsync(fixture.Source.MemberUserId, fixture.Source.MemberPersonId);
        await CatchUpWorkAsync(fixture.Provider, fixture.Source.TenantId);
        var after = await Scenario().When(new ListWork(fixture.Source.TenantId,
            fixture.Source.ProgramId, "mine")).ExpectSuccess();

        // Assert
        Assert.Equal("acknowledge", item.NextAction);
        Assert.Equal(1, before.Value.Counts.Total);
        Assert.Contains("Only team work", claim.Error!.Message, StringComparison.Ordinal);
        Assert.True(recorded.IsSuccess, recorded.Error?.Message);
        Assert.False((await fixture.ParticipantAsync(fixture.Source.MemberPersonId)).Acknowledgement!.RecordedOnBehalf);
        Assert.Empty(after.Value.Items);
    }

    static async Task CatchUpWorkAsync(IServiceProvider provider, Uuid tenantId)
    {
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var registrations = services.GetServices<WorkloadRegistration>().ToArray();
        var runner = new ProjectorRunner(services.GetRequiredService<IDomainEventReader>());
        foreach (var directory in services.GetServices<IAccountableWorkItemDirectoryReader>())
        {
            var registration = Assert.Single(registrations,
                candidate => candidate.Name == directory.ProjectorName);
            var projector = (Projector)services.GetRequiredService(registration.ComponentType);
            await new ProjectorScenario(new TenantId(tenantId.ToString())).RunAsync(projector);
            var checkpoint = await directory.LoadCheckpointAsync(tenantId);
            while (true)
            {
                var next = await runner.RunAsync(projector, checkpoint);
                if (next == checkpoint)
                    break;
                checkpoint = next;
            }
        }
    }

    sealed class Fixture : IAsyncDisposable
    {
        public required PolicyCampaignHandlerTests.Fixture Source { get; init; }
        public required ServiceProvider Provider { get; init; }
        public required CassieRepositoryTestDatabase Database { get; init; }
        public required PolicyVersionView Version { get; init; }
        public required Uuid CampaignId { get; init; }

        public static async Task<Fixture> CreateAsync(string affiliation = "client_personnel", string membership = "active")
        {
            // Retain real reviewed/approved policy, frozen roster and launched campaign before composing production dispatch.
            var source = await PolicyCampaignHandlerTests.Fixture.CreateAsync();
            CassieRepositoryTestDatabase? database = null;
            ServiceProvider? provider = null;
            try
            {
                var version = await source.ApprovePolicyAsync();
                var campaign = await source.LaunchAsync(version);
                database = await CassieRepositoryTestDatabase.OpenAsync();
                var services = new ServiceCollection();
                services.AddCompliance(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
                    ["Fitz:ApplicationName"] = "compliance",
                    ["Cassie:ConnectionString"] = database.ConnectionString
                }).Build(), developerAuthentication: true);
                var store = source.Provider.GetRequiredService<IEventStore>();
                services.AddSingleton(store);
                services.AddSingleton(source.Provider.GetRequiredService<IImmutableContentStore>());
                services.AddSingleton<IDomainEventReader>((IDomainEventReader)store);
                services.AddSingleton<IKvClient>(new InMemoryKvClient());
                services.AddSingleton<IAccessGrantPermissionAuthorizer>(new PermissionBackedAccessGrantPermissionAuthorizer(
                    new Permissions(source.ManagerUserId)));
                services.AddSingleton<ITenantActivity, ActiveTenant>();
                services.AddSingleton<ITenantMembershipDirectoryReader>(new Memberships(source.TenantId,
                    source.ManagerUserId, source.MemberUserId, affiliation, membership));
                provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
                await ProgramManagementServices.SeedAsync(provider, new ProgramRules(source.TenantId, source.ProgramId), program =>
                {
                    Assert.Null(program.Create("Security", new ProgramPlan(null, null, null, null, null, null),
                        RbacIds.Member(source.TenantId, source.ManagerUserId), "Client manager", DateTimeOffset.UtcNow));
                    return Result.Success;
                });
                return new Fixture { Source = source, Provider = provider, Database = database, Version = version, CampaignId = campaign.CampaignId };
            }
            catch (Exception original)
            {
                try
                {
                    try
                    {
                        if (provider is not null)
                            await provider.DisposeAsync();
                    }
                    finally
                    {
                        try
                        {
                            if (database is not null)
                                await database.DisposeAsync();
                        }
                        finally
                        {
                            await source.Provider.DisposeAsync();
                        }
                    }
                }
                catch (Exception cleanup)
                {
                    original.Data["Compliance.PolicyFixtureCleanupException"] = cleanup;
                }
                throw;
            }
        }

        /// <summary>Dispatches the request; an admitted acknowledgement is applied to its participant at once.</summary>
        public async Task<Result<OperationAcceptedResponse>> AcknowledgeAsync(Uuid actor, Uuid person, string transport = "http")
        {
            var revision = (await CampaignAsync()).Revision;
            await using var scope = Provider.CreateAsyncScope();
            var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(
                Source.Acknowledge(CampaignId, person, Version, revision),
                new RequestDispatchContext(ProgramManagementServices.Actor(actor),
                    transport == "http"
                        ? new HttpInvocation("PUT", "/synthetic/policy/acknowledgements", "/synthetic/policy/acknowledgements", "synthetic")
                        : transport == "mcp" ? new McpInvocation("synthetic.policy.acknowledge") : new DirectInvocation()),
                CancellationToken.None);
            if (result.IsSuccess)
            {
                var applied = await CampaignSeed.ApplyAdmittedAsync(Provider, Source.TenantId, CampaignId, person,
                    result.Value.OperationId, CampaignParticipantResultKind.PolicyAcknowledgement);
                Assert.True(applied.IsSuccess, applied.Error?.Message);
            }

            return result;
        }

        public Task<PolicyCampaignParticipantSnapshot> ParticipantAsync(Uuid person) =>
            CampaignSeed.ParticipantAsync(Provider, Source.TenantId, CampaignId, person);

        public Task<PolicyCampaignSnapshot> CampaignAsync() => CampaignSeed.CampaignAsync(Provider, Source.TenantId, CampaignId);

        public async ValueTask DisposeAsync()
        {
            await Provider.DisposeAsync();
            await Database.DisposeAsync();
            await Source.Provider.DisposeAsync();
        }
    }

    sealed class Permissions(Uuid manager) : IPermissionAuthorizer
    {
        public ValueTask<bool> IsAllowedAsync(Uuid tenantId, Uuid userId, Uuid memberId, string permission,
            CancellationToken ct = default) => ValueTask.FromResult(permission == IProgramReadRequest.ReadPermission || userId == manager);
    }

    sealed class Memberships(Uuid tenant, Uuid manager, Uuid member, string affiliation, string membership)
        : ITenantMembershipDirectoryReader
    {
        public ValueTask<TenantMembershipView?> GetAsync(string tenantId, Uuid userId, CancellationToken ct = default) =>
            ValueTask.FromResult<TenantMembershipView?>(tenantId == tenant.ToString() && (userId == manager || userId == member)
                && membership != "missing" ? new TenantMembershipView(userId, tenant,
                    membership == "firm_staff" ? "firm_staff" : affiliation, IsSuspended: membership == "suspended") : null);
        public async ValueTask<bool> IsMemberAsync(string tenantId, Uuid userId, CancellationToken ct = default) =>
            await GetAsync(tenantId, userId, ct) is not null;
        public ValueTask<Page<TenantMembershipView>> ListAsync(Uuid tenantId, int limit, string? cursor, CancellationToken ct = default) =>
            ValueTask.FromResult(new Page<TenantMembershipView>([], null));
    }
}
