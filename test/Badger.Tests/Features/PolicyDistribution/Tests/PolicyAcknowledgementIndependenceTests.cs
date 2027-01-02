using Badger.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.PolicyDistribution.Projections;
using Badger.Features.PolicyDistribution.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Readers;
using Badger.Features.Programs.Rules;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Readers;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Workforce.Rules;
using Badger.Tests.Features.AccessControl.Tests;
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
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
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
using Badger;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Incidents.Commands;
using Badger.Features.Policies.Models;
using Badger.Features.Programs.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Readers;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Queries;
using Badger.Features.Work.Readers;
using Badger.Features.Workforce.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Features.PolicyDistribution.Tests;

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
    public async Task ShouldPreserveCapturedLinksGivenLaterDurableRelinking()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        await AttestAssignmentHistoryFixture.SeedAsync(fixture.Provider, fixture.Source.TenantId, fixture.Source.MemberUserId);
        await using var scope = fixture.Provider.CreateAsyncScope();
        var guard = scope.ServiceProvider.GetRequiredService<PolicyAcknowledgementRecorderGuard>();
        var captured = await guard.CaptureAsync(fixture.Source.TenantId, fixture.Source.MemberPersonId,
            TestContext.Current.CancellationToken);
        await PersonLinkProcess.UnlinkAsync(fixture.Provider, fixture.Source.TenantId, fixture.Source.MemberPersonId,
            fixture.Source.MemberUserId, TestContext.Current.CancellationToken);

        // Act
        var original = await guard.EvaluateCapturedAsync(fixture.Source.TenantId, fixture.Source.MemberUserId, captured,
            TestContext.Current.CancellationToken);
        var current = await guard.EvaluateAsync(fixture.Source.TenantId, fixture.Source.MemberUserId,
            fixture.Source.MemberPersonId, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(original.IsSelf);
        Assert.Equal([fixture.Source.MemberUserId], original.Person.LinkedUserIds);
        Assert.False(current.IsSelf);
        Assert.False(current.CanRecordProxy);
        Assert.Empty(current.Person.LinkedUserIds);
        Assert.True(current.Person.CommittedStreamPosition > original.Person.CommittedStreamPosition);
    }

    [Fact]
    public async Task ShouldAcknowledgePersonallyGivenActorIsSecondLinkedMember()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        await PersonLinkProcess.LinkAsync(fixture.Provider, fixture.Source.TenantId, fixture.Source.MemberPersonId,
            fixture.Source.ManagerUserId, TestContext.Current.CancellationToken);
        await using var scope = fixture.Provider.CreateAsyncScope();
        var guard = scope.ServiceProvider.GetRequiredService<PolicyAcknowledgementRecorderGuard>();

        // Act
        var first = await guard.EvaluateAsync(fixture.Source.TenantId, fixture.Source.MemberUserId,
            fixture.Source.MemberPersonId, TestContext.Current.CancellationToken);
        var second = await guard.EvaluateAsync(fixture.Source.TenantId, fixture.Source.ManagerUserId,
            fixture.Source.MemberPersonId, TestContext.Current.CancellationToken);
        var other = await guard.EvaluateAsync(fixture.Source.TenantId, Uuid.CreateVersion4(),
            fixture.Source.MemberPersonId, TestContext.Current.CancellationToken);
        var result = await fixture.AcknowledgeAsync(fixture.Source.ManagerUserId, fixture.Source.MemberPersonId);

        // Assert
        Assert.True(first.IsSelf);
        Assert.True(second.IsSelf);
        Assert.False(second.CanRecordProxy);
        Assert.False(other.IsSelf);
        Assert.False(other.CanRecordProxy);
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.False((await fixture.ParticipantAsync(fixture.Source.MemberPersonId)).Acknowledgement!.RecordedOnBehalf);
    }

    [Fact]
    public async Task ShouldRefuseCapturedEligibilityGivenAnotherTenantsSnapshot()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        await using var scope = fixture.Provider.CreateAsyncScope();
        var guard = scope.ServiceProvider.GetRequiredService<PolicyAcknowledgementRecorderGuard>();
        var snapshot = await guard.CaptureAsync(fixture.Source.TenantId, fixture.Source.MemberPersonId,
            TestContext.Current.CancellationToken);

        // Act
        var result = await guard.EvaluateCapturedAsync(Uuid.CreateVersion4(), fixture.Source.MemberUserId, snapshot,
            TestContext.Current.CancellationToken);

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
        var before = await Scenario().When(new ListWork(fixture.Source.TenantId, fixture.Source.ProgramId, "mine"), TestContext.Current.CancellationToken).ExpectSuccess();
        var item = Assert.Single(before.Value.Items);
        Assert.Equal("record_acknowledgement", item.NextAction);
        await AttestAssignmentHistoryFixture.SeedAsync(fixture.Provider, fixture.Source.TenantId,
            fixture.Source.ManagerUserId, revoked);
        await CatchUpWorkAsync(fixture.Provider, fixture.Source.TenantId);

        // Act
        var denied = await fixture.AcknowledgeAsync(fixture.Source.ManagerUserId, fixture.Source.NonMemberPersonId);
        var after = await Scenario().When(new ListWork(fixture.Source.TenantId, fixture.Source.ProgramId, "mine"), TestContext.Current.CancellationToken).ExpectSuccess();
        var oversight = await Scenario().When(new GetWorkItem(fixture.Source.TenantId,
            fixture.Source.ProgramId, item.WorkItemId), TestContext.Current.CancellationToken).ExpectSuccess();
        await Scenario().When(new AssignWorkItem(Uuid.CreateVersion4(), fixture.Source.TenantId, fixture.Source.ProgramId,
            item.WorkItemId, 0, RbacIds.Member(fixture.Source.TenantId, fixture.Source.ManagerUserId)), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Forbidden);
        await Scenario().When(new DelegateWorkItem(Uuid.CreateVersion4(), fixture.Source.TenantId, fixture.Source.ProgramId,
            item.WorkItemId, 0, RbacIds.Member(fixture.Source.TenantId, fixture.Source.MemberUserId), "Reconcile source eligibility."), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Forbidden);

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
            fixture.Source.ProgramId, "mine"), TestContext.Current.CancellationToken).ExpectSuccess();
        var item = Assert.Single(before.Value.Items);

        // Act
        var assignment = await Scenario().When(new AssignWorkItem(Uuid.CreateVersion4(), fixture.Source.TenantId,
            fixture.Source.ProgramId, item.WorkItemId, 0,
            RbacIds.Member(fixture.Source.TenantId, fixture.Source.ManagerUserId)), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);
        var recorded = await fixture.AcknowledgeAsync(fixture.Source.ManagerUserId, fixture.Source.NonMemberPersonId);
        await CatchUpWorkAsync(fixture.Provider, fixture.Source.TenantId);
        var after = await Scenario().When(new ListWork(fixture.Source.TenantId,
            fixture.Source.ProgramId, "mine"), TestContext.Current.CancellationToken).ExpectSuccess();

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
            fixture.Source.ProgramId, "mine"), TestContext.Current.CancellationToken).ExpectSuccess();
        var item = Assert.Single(before.Value.Items);

        // Act
        await Scenario().When(new GetWorkItem(fixture.Source.TenantId,
            fixture.Source.ProgramId, item.WorkItemId), TestContext.Current.CancellationToken).ExpectSuccess();
        var claim = await Scenario().When(new ClaimWorkItem(Uuid.CreateVersion4(), fixture.Source.TenantId,
            fixture.Source.ProgramId, item.WorkItemId, 0), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Validation);
        var recorded = await fixture.AcknowledgeAsync(fixture.Source.MemberUserId, fixture.Source.MemberPersonId);
        await CatchUpWorkAsync(fixture.Provider, fixture.Source.TenantId);
        var after = await Scenario().When(new ListWork(fixture.Source.TenantId,
            fixture.Source.ProgramId, "mine"), TestContext.Current.CancellationToken).ExpectSuccess();

        // Assert
        Assert.Equal("acknowledge", item.NextAction);
        Assert.Equal(1, before.Value.Counts.Total);
        Assert.Contains("Only team work", claim.Error!.Message, StringComparison.Ordinal);
        Assert.True(recorded.IsSuccess, recorded.Error?.Message);
        Assert.False((await fixture.ParticipantAsync(fixture.Source.MemberPersonId)).Acknowledgement!.RecordedOnBehalf);
        Assert.Empty(after.Value.Items);
    }

    static async Task CatchUpWorkAsync(PortiaApplicationProvider provider, Uuid tenantId) =>
        await provider.RunUntilIdleAsync(new TenantId(tenantId.ToString()), TestContext.Current.CancellationToken);

    sealed class Fixture : IAsyncDisposable
    {
        public required PolicyCampaignHandlerTests.Fixture Source { get; init; }
        public required PortiaApplicationProvider Provider { get; init; }
        public required CassieRepositoryTestDatabase Database { get; init; }
        public required PolicyVersionView Version { get; init; }
        public required Uuid CampaignId { get; init; }

        public static async Task<Fixture> CreateAsync(string affiliation = "client_personnel", string membership = "active")
        {
            // Retain real reviewed/approved policy, frozen roster and launched campaign before composing production dispatch.
            var source = await PolicyCampaignHandlerTests.Fixture.CreateAsync();
            CassieRepositoryTestDatabase? database = null;
            PortiaApplicationProvider? provider = null;
            try
            {
                var version = await source.ApprovePolicyAsync();
                var campaign = await source.LaunchAsync(version);
                database = await CassieRepositoryTestDatabase.OpenAsync();
                provider = new PortiaApplicationProvider(builder =>
                {
                    var services = builder.Services;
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
                });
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
