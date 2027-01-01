using Badger;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.Boundaries.Commands;
using Badger.Features.Boundaries.Models;
using Badger.Features.Boundaries.Projections;
using Badger.Features.Boundaries.Queries;
using Badger.Features.Boundaries.Readers;
using Badger.Features.Commitments.Aggregates;
using Badger.Features.Commitments.Commands;
using Badger.Features.ControlMappings.Commands;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Criteria.Commands;
using Badger.Features.Criteria.Models;
using Badger.Features.Evaluations.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Commands;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Policies.Rules;
using Badger.Features.PolicyDistribution.Aggregates;
using Badger.Features.PolicyDistribution.Commands;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.PolicyDistribution.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Commands;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Models;
using Badger.Features.Programs.Projections;
using Badger.Features.Programs.Rules;
using Badger.Features.Readiness.Commands;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Commands;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Readers;
using Badger.Features.Work.Rules;
using Badger.Features.Workforce.Rules;
using Badger.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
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
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
namespace Badger.Tests.Features.AccessControl.Tests;

[Trait("Category", "CassieIntegration")]
public sealed class AttestProgramManagementWriteWallTests
{
    static readonly Uuid Tenant = Uuid.CreateVersion4();
    static readonly Uuid User = Uuid.CreateVersion4();
    static readonly Uuid Program = Uuid.CreateVersion4();
    static readonly DateTimeOffset Now = new(2026, 10, 7, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("program")]
    [InlineData("service")]
    [InlineData("boundary")]
    [InlineData("commitment")]
    [InlineData("mapping")]
    [InlineData("overlay")]
    [InlineData("evaluation_plan")]
    [InlineData("finding")]
    [InlineData("readiness")]
    [InlineData("training")]
    public async Task ShouldDenyClientManagementRecordGivenActualAttestHistoryAndOrdinaryProgramGrant(string operation)
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(
            [.. CassieProgramSchema.Statements, .. CassieBoundarySchema.Statements], ct: TestContext.Current.CancellationToken);
        await using var provider = Compose(database);
        await ProgramManagementServices.SeedAsync(provider, new ProgramRules(Tenant, Program), source =>
        {
            Assert.Null(source.Create("Security", new ProgramPlan(null, null, null, null, null, null),
                RbacIds.Member(Tenant, User), "Client administrator", Now));
            return Result.Success;
        });
        await AttestAssignmentHistoryFixture.SeedAsync(provider, Tenant, User, revoked: true);
        await using var scope = provider.CreateAsyncScope();
        var bus = scope.ServiceProvider.GetRequiredService<IRequestBus>();
        var context = new RequestDispatchContext(ProgramManagementServices.Actor(User),
            new HttpInvocation("POST", "/synthetic/program-management", "/synthetic/program-management", "synthetic"));

        // Act
        var error = operation switch
        {
            "program" => (await bus.DispatchAsync(new CreateProgram(Uuid.CreateVersion4(), Tenant, "New program",
                new ProgramPlan(null, null, null, null, null, null), Uuid.CreateVersion4()), context, CancellationToken.None)).Error,
            "service" => (await bus.DispatchAsync(new CreateClientService(Uuid.CreateVersion4(), Tenant, Program, "Service",
                "Client service purpose", "Client owner"), context, CancellationToken.None)).Error,
            "boundary" => (await bus.DispatchAsync(new CreateBoundary(Uuid.CreateVersion4(), Tenant, Program,
                new BoundaryContent("Client boundary", "readiness", ["security"], [])), context, CancellationToken.None)).Error,
            "commitment" => (await bus.DispatchAsync(new CreateCommitmentDraft(Badger.Features.Commitments.Aggregates.CommitmentDraft.IdFor(Tenant, Program, "commitment", "COM-1"), Tenant, Program,
                Uuid.CreateVersion4(), "commitment", "COM-1", "Commitment statement", "Context", "Source"), context, CancellationToken.None)).Error,
            "mapping" => (await bus.DispatchAsync(new ProposeCriterionNotApplicable(Uuid.CreateVersion4(), Tenant, Program,
                Uuid.CreateVersion4(), "CC1.1", 0, "Client applicability decision"), context, CancellationToken.None)).Error,
            "overlay" => (await bus.DispatchAsync(new SetCriteriaTextOverlay(Uuid.CreateVersion4(), Tenant, Uuid.CreateVersion4(),
                "CC1.1", 0, new CriteriaTextOverlayContent("Licensed text", "Supplier", "License",
                    new CriteriaOverlayUsageFlags(true, false))), context, CancellationToken.None)).Error,
            "evaluation_plan" => (await bus.DispatchAsync(new DefineControlEvaluationPlan(Tenant, Program,
                Uuid.CreateVersion4(), Uuid.CreateVersion4(), 0, "Review control design", [], true), context, CancellationToken.None)).Error,
            "finding" => (await bus.DispatchAsync(new RaiseFinding(Uuid.CreateVersion4(), Tenant, Program,
                new FindingSource("manual", null, null, "Client source finding"), "Finding", "Description", "moderate",
                "Client scope", RbacIds.Member(Tenant, User), new DateOnly(2027, 1, 1)), context, CancellationToken.None)).Error,
            "readiness" => (await bus.DispatchAsync(new RunReadinessAssessment(Uuid.CreateVersion4(), Tenant, Program, 0,
                Now), context, CancellationToken.None)).Error,
            "training" => (await bus.DispatchAsync(new DefineTrainingRequirement(TrainingRequirementIdentity.IdFor(Tenant, Program, "TR-1"), Tenant, Program, "TR-1",
                new TrainingRequirementContent("Security training", "Training description", "core_security", null,
                    "manual")), context, CancellationToken.None)).Error,
            _ => throw new InvalidOperationException()
        };

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, error?.Kind);
        Assert.Contains("Attest", error!.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ShouldPreserveOwnPersonalPolicyAcknowledgementGivenActualAttestHistoryAndOnlyOrdinaryReadGrant()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(
            [.. CassieProgramSchema.Statements, .. CassieBoundarySchema.Statements], ct: TestContext.Current.CancellationToken);
        await using var provider = Compose(database, readOnly: true);
        await SeedProgramAsync(provider);
        var personId = Uuid.CreateVersion4();
        var campaignId = Uuid.CreateVersion4();
        var memberId = RbacIds.Member(Tenant, User);
        var actor = ActorReference.ForMember(memberId, "Client participant");
        await ProgramManagementServices.SeedAsync(provider, new PersonRules(Tenant, personId), person =>
        {
            Assert.True(person.Record("Client participant", null, actor, Now).IsSuccess);
            Assert.Null(person.CorrelateMembership(1, User, actor, Now));
            return Result.Success;
        });
        await CampaignSeed.LaunchAsync(provider, Tenant, Program, campaignId,
            new CampaignSubject("policy", Uuid.CreateVersion4(), "POL-1", "Synthetic frozen policy", 1,
                "synthetic-pinned-policy-hash"), PolicyAudience.CoreSecurity, [], Uuid.CreateVersion4(),
            "synthetic-frozen-roster-hash", new RosterAudience(
                new Dictionary<Uuid, RosterMatch>
                {
                    [personId] = new(personId, "Client participant", "employee", "Engineering", new DateOnly(2025, 1, 1)),
                }, new HashSet<Uuid> { personId }), new DateOnly(2027, 1, 1), null, actor, memberId, Now);
        await AttestAssignmentHistoryFixture.SeedAsync(provider, Tenant, User, revoked: true);
        await using var scope = provider.CreateAsyncScope();

        // Act
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(
            new AcknowledgePolicy(Uuid.CreateVersion4(), Tenant, Program, campaignId, personId, 1,
                "synthetic-pinned-policy-hash", PolicyDistributionCampaign.DefaultAcknowledgementText, 1),
            new RequestDispatchContext(ProgramManagementServices.Actor(User),
                new HttpInvocation("POST", "/synthetic/policy-acknowledgement", "/synthetic/policy-acknowledgement", "synthetic")),
            CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        var applied = await CampaignSeed.ApplyAdmittedAsync(provider, Tenant, campaignId, personId,
            result.Value!.OperationId, CampaignParticipantResultKind.PolicyAcknowledgement);
        Assert.True(applied.IsSuccess, applied.Error?.Message);
        var acknowledgement = (await CampaignSeed.ParticipantAsync(provider, Tenant, campaignId, personId))
            .Acknowledgement!;
        Assert.False(acknowledgement.RecordedOnBehalf);
        Assert.Equal(personId.ToString(), acknowledgement.Performer.Id);
        Assert.Equal(memberId.ToString(), acknowledgement.Recorder.Id);
    }

    [Theory]
    [InlineData("advisory", true)]
    [InlineData("attest", false)]
    public async Task ShouldPermitProgramManagementGivenNoSameClientActualAttestHistory(string practice,
        bool sameClient)
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(
            [.. CassieProgramSchema.Statements, .. CassieBoundarySchema.Statements], ct: TestContext.Current.CancellationToken);
        await using var provider = Compose(database);
        await AttestAssignmentHistoryFixture.SeedAsync(provider, sameClient ? Tenant : Uuid.CreateVersion4(),
            User, revoked: true, practice: practice);
        await using var scope = provider.CreateAsyncScope();

        // Act
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().SendAsync(
            new CreateProgram(Uuid.CreateVersion4(), Tenant, "New program", new ProgramPlan(null, null, null, null, null, null), Uuid.CreateVersion4()),
            ProgramManagementServices.Actor(User), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
    }

    [Fact]
    public async Task ShouldPreserveSharedBoundaryReadGivenActualAttestHistoryAndOrdinaryProgramGrant()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(
            [.. CassieProgramSchema.Statements, .. CassieBoundarySchema.Statements], ct: TestContext.Current.CancellationToken);
        await using var provider = Compose(database);
        await SeedProgramAsync(provider);
        await using var scope = provider.CreateAsyncScope();
        var bus = scope.ServiceProvider.GetRequiredService<IRequestBus>();
        var actor = ProgramManagementServices.Actor(User);
        var created = await bus.SendAsync(new CreateBoundary(Uuid.CreateVersion4(), Tenant, Program,
            new BoundaryContent("Client boundary", "readiness", ["security"], [])), actor, TestContext.Current.CancellationToken);
        Assert.True(created.IsSuccess, created.Error?.Message);
        await ProjectBoundariesAsync(scope.ServiceProvider);
        await AttestAssignmentHistoryFixture.SeedAsync(provider, Tenant, User, revoked: true);

        // Act
        var read = await bus.SendAsync(new GetBoundary(Tenant, created.Value!.BoundaryId), actor, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(read.IsSuccess, read.Error?.Message);
        Assert.Equal("Client boundary", read.Value!.Draft!.Content.Statement);
    }

    static Task SeedProgramAsync(IServiceProvider provider) => ProgramManagementServices.SeedAsync(provider,
        new ProgramRules(Tenant, Program), program =>
        {
            Assert.Null(program.Create("Security", new ProgramPlan(null, null, null, null, null, null),
                RbacIds.Member(Tenant, User), "Client administrator", Now));
            return Result.Success;
        });

    static async Task ProjectBoundariesAsync(IServiceProvider services)
    {
        var events = services.GetRequiredService<IDomainEventReader>();
        var projection = services.GetRequiredService<IBoundaryDirectoryProjection>();
        var identity = new CheckpointIdentity(CassieBoundaryDirectory.ProjectorName, EventStreamPattern.ForPattern(Tenant.ToString()));
        await using var batch = await projection.BeginAsync(new ProjectionBatchContext(identity, ProjectionCheckpoint.Start));
        var cursor = ProjectionCheckpoint.Start.Cursor;
        await foreach (var record in events.ReadAsync(identity.Pattern, cursor, CancellationToken.None))
        {
            await projection.ApplyAsync(record.Event, CancellationToken.None);
            cursor = record.NextCursor;
        }
        await batch.CommitAsync(new ProjectionCheckpoint(cursor));
    }

    static ServiceProvider Compose(CassieRepositoryTestDatabase database, bool readOnly = false)
    {
        var services = new ServiceCollection();
        services.AddCompliance(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
            ["Fitz:ApplicationName"] = "compliance",
            ["Cassie:ConnectionString"] = database.ConnectionString,
        }).Build(), developerAuthentication: true);
        var events = new InMemoryEventStore();
        services.AddSingleton<IEventStore>(events);
        services.AddSingleton<IDomainEventReader>(events);
        services.AddSingleton<IKvClient>(new InMemoryKvClient());
        services.AddSingleton<ITenantActivity>(new ActiveTenant());
        services.AddSingleton<ITenantMembershipDirectoryReader>(new Memberships());
        services.AddSingleton<ICriteriaPublicationAuthority>(new ProgramSeeds.FixturePublicationAuthority());
        services.AddSingleton<IAccessAdmissionAuthority>(new ProgramSeeds.FixtureAdmissionAuthority(TimeProvider.System));
        services.AddSingleton<IAccessGrantPermissionAuthorizer>(new PermissionBackedAccessGrantPermissionAuthorizer(
            readOnly ? new ReadOnlyPermissions() : new RecordingPermissionAuthorizer(true)));
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    sealed class ReadOnlyPermissions : IPermissionAuthorizer
    {
        public ValueTask<bool> IsAllowedAsync(Uuid tenantId, Uuid userId, Uuid memberId,
            string permission, CancellationToken ct = default) =>
            ValueTask.FromResult(permission == IProgramReadRequest.ReadPermission);
    }

    sealed class Memberships : ITenantMembershipDirectoryReader
    {
        public ValueTask<TenantMembershipView?> GetAsync(string tenantId, Uuid userId, CancellationToken ct = default) =>
            ValueTask.FromResult<TenantMembershipView?>(tenantId == Tenant.ToString() && userId == User
                ? new TenantMembershipView(userId, Tenant, "client_personnel") : null);
        public ValueTask<bool> IsMemberAsync(string tenantId, Uuid userId, CancellationToken ct = default) =>
            ValueTask.FromResult(tenantId == Tenant.ToString() && userId == User);
        public ValueTask<Page<TenantMembershipView>> ListAsync(Uuid tenantId, int limit, string? cursor,
            CancellationToken ct = default) => ValueTask.FromResult(new Page<TenantMembershipView>([], null));
    }
}
