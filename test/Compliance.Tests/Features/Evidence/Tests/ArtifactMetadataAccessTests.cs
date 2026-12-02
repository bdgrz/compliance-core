using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text.Json;
using Bdgrz.Compliance.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Bdgrz.Compliance.Features.AccessControl.Contracts;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.AccessControl.Processes;
using Bdgrz.Compliance.Features.AccessControl.Readers;
using Bdgrz.Compliance.Features.AccessControl.Services;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.AuditPackages.Models;
using Bdgrz.Compliance.Features.AuditPackages.Rules;
using Bdgrz.Compliance.Features.AuditPopulations.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Processes;
using Bdgrz.Compliance.Features.Boundaries.Rules;
using Bdgrz.Compliance.Features.ControlMappings.History;
using Bdgrz.Compliance.Features.Controls.Contracts;
using Bdgrz.Compliance.Features.Evaluations.Rules;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.Evidence.Rules;
using Bdgrz.Compliance.Features.Evidence.Services;
using Bdgrz.Compliance.Features.Incidents.Rules;
using Bdgrz.Compliance.Features.NamedRecords.Contracts;
using Bdgrz.Compliance.Features.NamedRecords.Processes;
using Bdgrz.Compliance.Features.NativeOperations.History;
using Bdgrz.Compliance.Features.NativeOperations.Models;
using Bdgrz.Compliance.Features.Operations.History;
using Bdgrz.Compliance.Features.Operations.Models;
using Bdgrz.Compliance.Features.Operations.Rules;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Programs.Readers;
using Bdgrz.Compliance.Features.Programs.Rules;
using Bdgrz.Compliance.Features.Providers.History;
using Bdgrz.Compliance.Features.Providers.Rules;
using Bdgrz.Compliance.Features.Readiness.Models;
using Bdgrz.Compliance.Features.Readiness.Rules;
using Bdgrz.Compliance.Features.Remediation.Processes;
using Bdgrz.Compliance.Features.Responsibilities.Rules;
using Bdgrz.Compliance.Features.Retention.Models;
using Bdgrz.Compliance.Features.Snapshots.Projections;
using Bdgrz.Compliance.Features.SourceFacts.Contracts;
using Bdgrz.Compliance.Features.SourceFacts.Models;
using Bdgrz.Compliance.Features.SourceFacts.Rules;
using Bdgrz.Compliance.Features.SystemDescription.Projections;
using Bdgrz.Compliance.Features.Tenants.Models;
using Bdgrz.Compliance.Features.Tenants.Processes;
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
using Bdgrz.Compliance.Tests.Features.Examinations.Tests;
using Bdgrz.Compliance.Tests.Features.Exports.Tests;
using Bdgrz.Compliance.Tests.Features.Incidents.Tests;
using Bdgrz.Compliance.Tests.Features.Independence.Tests;
using Bdgrz.Compliance.Tests.Features.MethodologyTemplates.Tests;
using Bdgrz.Compliance.Tests.Features.NamedRecords.Tests;
using Bdgrz.Compliance.Tests.Features.NativeOperations.Tests;
using Bdgrz.Compliance.Tests.Features.Operations.Tests;
using Bdgrz.Compliance.Tests.Features.Policies.Tests;
using Bdgrz.Compliance.Tests.Features.PolicyDistribution.Tests;
using Bdgrz.Compliance.Tests.Features.Processes.Tests;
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
using Bdgrz.Compliance.Features.AccessControl.Commands;
using Bdgrz.Compliance.Features.AccessControl.Events;
using Bdgrz.Compliance.Features.AccessControl.Projections;
using Bdgrz.Compliance.Features.Evidence.Aggregates;
using Bdgrz.Compliance.Features.Evidence.Events;
using Bdgrz.Compliance.Features.Evidence.Queries;
using Bdgrz.Compliance.Features.Exports.Commands;
using Bdgrz.Compliance.Features.Incidents.Commands;
using Bdgrz.Compliance.Features.Processes.Models;
using Bdgrz.Compliance.Features.Programs.Models;
using Bdgrz.Compliance.Features.Providers.Aggregates;
using Bdgrz.Compliance.Features.Retention.Commands;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
using Bdgrz.Compliance.Features.TechnologyInventory.Aggregates;
using Bdgrz.Compliance.Features.TechnologyInventory.Models;
using Bdgrz.Compliance.Features.Tenants.Aggregates;
using Bdgrz.Compliance.Features.Tenants.Projections;
using Bdgrz.Compliance.Tests;
namespace Bdgrz.Compliance.Tests.Features.Evidence.Tests;

[Trait("Category", "CassieIntegration")]
public sealed class ArtifactMetadataAccessTests
{
    [Fact]
    public async Task ShouldIssueExactArtifactScopeGivenCurrentAdministratorAndCanonicalArtifact()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        var request = fixture.Grant(fixture.ArtifactId, BuiltInRbac.ViewerRoleId(fixture.TenantId));

        // Act
        var result = await fixture.DispatchAsync(request);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        var retained = await ProgramManagementServices.HydrateAsync(fixture.Provider,
            new AccessGrant(fixture.TenantId, request.GrantId));
        Assert.True(retained.CommittedStreamPosition > 0);
    }

    [Fact]
    public async Task ShouldReadNativeMetadataGivenExplicitArtifactGrant()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        Assert.True((await fixture.DispatchAsync(fixture.Grant(fixture.ArtifactId,
            BuiltInRbac.ViewerRoleId(fixture.TenantId)))).IsSuccess);
        await fixture.ProjectAsync();

        // Act
        var result = await fixture.ReadAsync();

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal("restricted", result.Value.Content!.HandlingClass);
        Assert.Equal(EvidenceArtifactStates.PendingInspection, result.Value.State);
        Assert.Equal(new string('a', 64), result.Value.ContentSha256);
    }

    [Fact]
    public async Task ShouldCaptureExactRegistrationIdentityGivenNativeMalwareRelease()
    {
        // Arrange: inspector verdict and rescan rationale are synthetic test facts, not provider qualification.
        await using var fixture = await Fixture.CreateAsync();
        await fixture.AllowAsync();
        await fixture.InspectAsync(EvidenceInspectionOutcome.Malware);
        await ProgramManagementServices.SeedAsync(fixture.Provider, new EvidenceArtifact(fixture.TenantId, fixture.ArtifactId), artifact =>
        {
            Assert.Null(artifact.ReleaseQuarantine(artifact.Revision, Uuid.CreateVersion4(),
                Fixture.Now, "Synthetic clean rescan", ActorReference.ForMember(
                    RbacIds.Member(fixture.TenantId, fixture.UserId), "Collector"), Fixture.Now));
            return Result.Success;
        });
        var retained = await fixture.HydrateAsync();

        // Act
        var result = await fixture.ReadAsync();
        await using var scope = fixture.Provider.CreateAsyncScope();
        var captured = await scope.ServiceProvider.GetRequiredService<EvidenceArtifactMetadataRead>()
            .GetCapturedAsync(fixture.TenantId, fixture.ArtifactId, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(EvidenceArtifactStates.Available, result.Value.State);
        Assert.Null(result.Value.StateReason);
        Assert.Equal(3UL, result.Value.SourcePosition);
        Assert.True(captured.IsSuccess, captured.Error?.Message);
        Assert.Equal(retained.Registration!.Metadata.EventId, captured.Value.RegistrationEventId);
        Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            retained.Registration, ComplianceCoreJsonContext.Default.EvidenceArtifactRegistered))), captured.Value.RegistrationPayloadSha256);
    }

    [Theory]
    [InlineData("public", false)]
    [InlineData("internal", false)]
    [InlineData("confidential", true)]
    [InlineData("restricted", true)]
    public async Task ShouldPreserveClassificationAndNativeFactsGivenExactGrantOverHttpOrMcp(string classification, bool mcp)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(classification: classification);
        await fixture.AllowAsync();
        var before = await fixture.HydrateAsync();

        // Act
        var result = await fixture.ReadAsync(invocation: mcp ? new McpInvocation("artifact-metadata") : null);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(classification, result.Value.Content!.HandlingClass);
        Assert.Equal(new DateOnly(2026, 12, 31), result.Value.Content.PeriodEnd);
        Assert.Equal(RbacIds.Member(fixture.TenantId, fixture.UserId).ToString(), result.Value.Collector.Id);
        Assert.Equal(before.CommittedStreamPosition, result.Value.SourcePosition);
        Assert.Equal(before.CommittedStreamPosition, (await fixture.HydrateAsync()).CommittedStreamPosition);
    }

    [Theory]
    [InlineData("none")]
    [InlineData("organization")]
    [InlineData("program")]
    [InlineData("information_asset")]
    public async Task ShouldHideExistingAndAbsentMetadataGivenNoExactArtifactGrant(string scope)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        if (scope != "none")
        {
            AccessGrantScope grantScope;
            if (scope == "organization")
                grantScope = new(AccessGrantScopeKind.Organization, fixture.TenantId);
            else if (scope == "program")
            {
                var program = Uuid.CreateVersion4();
                await ProgramManagementServices.SeedAsync(fixture.Provider, new ProgramRules(fixture.TenantId, program), item =>
                {
                    Assert.Null(item.Create("Program", new ProgramPlan(null, null, null, null, null, null), fixture.UserId, "Administrator", Fixture.Now));
                    return Result.Success;
                });
                grantScope = new(AccessGrantScopeKind.Program, program);
            }
            else
            {
                // Real different resource type deliberately shares the UUID; its exact grant must not authorize this artifact.
                await ProgramManagementServices.SeedAsync(fixture.Provider, new InformationAsset(fixture.TenantId, fixture.ArtifactId), item =>
                    item.Record(new InformationAssetContent("Different resource", "public", "M0-D16", fixture.UserId, null, "active"),
                        ActorReference.ForMember(RbacIds.Member(fixture.TenantId, fixture.UserId), "Administrator"), Fixture.Now));
                grantScope = new(AccessGrantScopeKind.SharedResource, fixture.ArtifactId, TechnologyInventoryResourceTypes.InformationAsset);
            }
            Assert.True((await fixture.DispatchAsync(fixture.Grant(fixture.ArtifactId, BuiltInRbac.ViewerRoleId(fixture.TenantId)) with
            {
                Proposal = fixture.Grant(fixture.ArtifactId, BuiltInRbac.ViewerRoleId(fixture.TenantId)).Proposal with { Scope = grantScope }
            })).IsSuccess);
            await fixture.ProjectAsync();
        }

        // Act
        var existing = await fixture.ReadAsync();
        var absent = await fixture.ReadAsync(artifactId: Uuid.CreateVersion4());

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, existing.Error!.Kind);
        Assert.Equal(existing.Error.Message, absent.Error!.Message);
        Assert.Equal(RequestErrorKind.NotFound, absent.Error.Kind);
    }

    [Theory]
    [InlineData("revoked")]
    [InlineData("permission_removed")]
    [InlineData("suspended")]
    [InlineData("deprovisioned")]
    [InlineData("inactive_tenant")]
    public async Task ShouldRefuseStaleProjectedAuthorityGivenCurrentSourceRevocation(string change)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        var grant = await fixture.AllowAsync();
        Assert.True((await fixture.ReadAsync()).IsSuccess);
        await fixture.RevokeAuthorityAsync(change, grant);

        // Act
        var result = await fixture.ReadAsync(invocation: new McpInvocation("artifact-metadata"));

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, result.Error!.Kind);
    }

    [Fact]
    public async Task ShouldRefuseBorrowedCurrentMembershipGivenForeignCanonicalUserInRetainedSource()
    {
        // Arrange: retain a valid-shaped wrong-identity source while the genuine membership projection remains current.
        await using var fixture = await Fixture.CreateAsync();
        await fixture.AllowAsync();
        var member = await ProgramManagementServices.HydrateAsync(fixture.Provider, new Member(fixture.TenantId, fixture.UserId));
        var malformed = MemberFacts.Registered(fixture.TenantId, member.Id, Uuid.CreateVersion4(),
            "client_personnel", member.MembershipEpisodeId);
        malformed.AttachMetadata(new DomainEventMetadata(Uuid.CreateVersion4(), member.Id,
            member.CommittedStreamPosition + 1, Fixture.Now, null, null, false));
        await fixture.Provider.GetRequiredService<IEventStore>().AppendAsync(member.Stream,
            member.CommittedStreamPosition, [malformed], CancellationToken.None);

        // Act
        var result = await fixture.ReadAsync();

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.NotFound, result.Error!.Kind);
    }

    [Theory]
    [InlineData("anonymous")]
    [InlineData("system")]
    [InlineData("nonmember")]
    [InlineData("foreign_tenant")]
    [InlineData("other_artifact")]
    public async Task ShouldRefuseBorrowedArtifactAuthorityGivenActorOrResourceMismatch(string change)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        await fixture.AllowAsync();
        var actor = change switch
        {
            "anonymous" => RequestActor.Anonymous,
            "system" => RequestActor.System,
            "nonmember" => ProgramManagementServices.Actor(Uuid.CreateVersion4()),
            _ => ProgramManagementServices.Actor(fixture.UserId)
        };

        // Act
        var result = await fixture.ReadAsync(tenantId: change == "foreign_tenant" ? Uuid.CreateVersion4() : null,
            artifactId: change == "other_artifact" ? Uuid.CreateVersion4() : null, actor: actor);

        // Assert
        Assert.Equal(change is "anonymous" or "system" ? RequestErrorKind.Unauthorized : RequestErrorKind.NotFound, result.Error!.Kind);
    }

    [Theory]
    [InlineData(EvidenceInspectionOutcome.SecretDetected, "secret_detected")]
    [InlineData(EvidenceInspectionOutcome.Invalid, "invalid")]
    public async Task ShouldExposeOnlyPermittedTombstoneGivenRejectedUpload(EvidenceInspectionOutcome outcome, string reason)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        await fixture.AllowAsync();
        // Explicit synthetic inspector verdict exercises canonical source behavior, not a production scanner.
        await fixture.InspectAsync(outcome);

        // Act
        var result = await fixture.ReadAsync();
        var json = JsonSerializer.Serialize(result.Value, ComplianceCoreJsonContext.Default.EvidenceArtifactMetadataView);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.Content);
        Assert.Equal(EvidenceArtifactStates.Rejected, result.Value.State);
        Assert.Equal(reason, result.Value.StateReason);
        Assert.Equal(42, result.Value.ContentLength);
        Assert.Equal(Fixture.Now, result.Value.RegisteredAt);
        Assert.DoesNotContain("Restricted native evidence", json);
        Assert.DoesNotContain("Source description", json);
        Assert.DoesNotContain("Native source", json);
        Assert.DoesNotContain("period_start", json);
    }

    [Theory]
    [InlineData(EvidenceInspectionOutcome.Clean, "available")]
    [InlineData(EvidenceInspectionOutcome.Malware, "quarantined")]
    public async Task ShouldReportCurrentAvailabilityWithoutIssuingDeliveryGivenCanonicalInspection(EvidenceInspectionOutcome outcome, string state)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        await fixture.AllowAsync();
        await fixture.InspectAsync(outcome);

        // Act
        var result = await fixture.ReadAsync();

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(state, result.Value.State);
        Assert.NotNull(result.Value.Content);
        Assert.Equal(2UL, result.Value.SourcePosition);
    }

    [Theory]
    [InlineData("source")]
    [InlineData("grant")]
    [InlineData("member")]
    public async Task ShouldRefuseOldMetadataGivenSourceOrAuthorityChangeDuringRead(string change)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        var grant = await fixture.AllowAsync();
        fixture.Faults.OnArtifactRead = change == "source" ? () => fixture.InspectAsync(EvidenceInspectionOutcome.Malware) :
            () => fixture.RevokeAuthorityAsync(change == "grant" ? "revoked" : "deprovisioned", grant);

        // Act
        var result = await fixture.ReadAsync();

        // Assert
        Assert.Equal(change == "source" ? RequestErrorKind.Conflict : RequestErrorKind.NotFound, result.Error!.Kind);
        if (change == "source")
            Assert.True(result.Error.IsTransient);
    }

    [Fact]
    public async Task ShouldRefuseMetadataGivenIncompleteAuthoritativeEnumeration()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        await fixture.AllowAsync();
        fixture.Faults.HideArtifactEvents = true;

        // Act
        var result = await fixture.ReadAsync();

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error!.Kind);
        Assert.True(result.Error.IsTransient);
    }

    [Fact]
    public async Task ShouldPreserveRemovedArtifactPermissionGivenFullBootstrapReplay()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        await fixture.AllowAsync();
        await RbacPermissionFacts.RevokeAsync(fixture.Provider, fixture.TenantId,
            BuiltInRbac.ViewerRoleId(fixture.TenantId), RbacPermissions.EvidenceArtifactRead);
        await fixture.ProjectAsync();
        var before = await fixture.TenantEventsAsync();

        // Act
        await fixture.ReplayBootstrapAsync();
        await fixture.ProjectAsync();
        var result = await fixture.ReadAsync();
        var after = await fixture.TenantEventsAsync();

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, result.Error!.Kind);
        Assert.Equal(before.Count, after.Count);
        var permission = await ProgramManagementServices.HydrateAsync(fixture.Provider,
            new RolePermission(fixture.TenantId, BuiltInRbac.ViewerRoleId(fixture.TenantId), RbacPermissions.EvidenceArtifactRead));
        Assert.False(permission.IsAssigned);
        Assert.Equal(2UL, permission.Version);
        await RbacPermissionFacts.GrantAsync(fixture.Provider, fixture.TenantId,
            BuiltInRbac.ViewerRoleId(fixture.TenantId), RbacPermissions.EvidenceArtifactRead);
        await fixture.ProjectAsync();
        Assert.True((await fixture.ReadAsync()).IsSuccess);
    }

    [Theory]
    [InlineData("event_id")]
    [InlineData("aggregate_id")]
    public async Task ShouldRefusePrivateRegistrationCapsuleGivenSameBusinessPayloadWithChangedSourceIdentity(string change)
    {
        // Arrange: isolated enumeration fault preserves stream/offset/payload while changing retained envelope identity.
        await using var fixture = await Fixture.CreateAsync();
        await fixture.AllowAsync();
        fixture.Faults.RegistrationIdentity = change;

        // Act
        var read = await fixture.ReadAsync();
        await using var scope = fixture.Provider.CreateAsyncScope();
        var captured = await scope.ServiceProvider.GetRequiredService<EvidenceArtifactMetadataRead>()
            .GetCapturedAsync(fixture.TenantId, fixture.ArtifactId, CancellationToken.None);

        // Assert
        Assert.False(read.IsSuccess);
        Assert.Equal(RequestErrorKind.NotFound, read.Error!.Kind);
        Assert.False(captured.IsSuccess);
        Assert.Equal(RequestErrorKind.NotFound, captured.Error!.Kind);
    }

    [Theory]
    [InlineData("rejected_release")]
    [InlineData("release_pending")]
    [InlineData("duplicate_registration")]
    [InlineData("second_inspection")]
    [InlineData("unknown_reason")]
    [InlineData("foreign_inspection")]
    public async Task ShouldRefuseMetadataAndNewGrantWithoutAppendGivenImpossibleRetainedSource(string change)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync();
        await fixture.AllowAsync();
        if (change == "rejected_release")
            await fixture.InspectAsync(EvidenceInspectionOutcome.SecretDetected);
        else if (change == "second_inspection")
            await fixture.InspectAsync(EvidenceInspectionOutcome.Clean);
        var source = await fixture.HydrateAsync();
        DomainEvent malformed = change switch
        {
            "rejected_release" or "release_pending" => new EvidenceArtifactQuarantineReleased(fixture.TenantId,
                fixture.ArtifactId, source.Revision + 1, Uuid.CreateVersion4(), "clean", Fixture.Now,
                "Cannot change a rejected or pending source", source.Registration!.Collector, Fixture.Now),
            "duplicate_registration" => new EvidenceArtifactRegistered(fixture.TenantId, fixture.ArtifactId,
                source.Content!, source.ContentSha256!, source.ContentLength!.Value, source.Registration!.Collector, Fixture.Now),
            _ => new EvidenceArtifactInspected(change == "foreign_inspection" ? Uuid.CreateVersion4() : fixture.TenantId,
                fixture.ArtifactId, EvidenceArtifactStates.Rejected, change == "unknown_reason" ? "not_a_verdict" :
                    EvidenceArtifactStates.SecretDetected, Fixture.Now)
        };
        malformed.AttachMetadata(new DomainEventMetadata(Uuid.CreateVersion4(), fixture.ArtifactId,
            source.CommittedStreamPosition + 1, Fixture.Now, null, null, false));
        await fixture.Provider.GetRequiredService<IEventStore>().AppendAsync(source.Stream,
            source.CommittedStreamPosition, [malformed], CancellationToken.None);
        var newGrant = fixture.Grant(fixture.ArtifactId, BuiltInRbac.ViewerRoleId(fixture.TenantId));

        // Act
        var read = await fixture.ReadAsync();
        var issue = await fixture.DispatchAsync(newGrant);
        var retained = await ProgramManagementServices.HydrateAsync(fixture.Provider,
            new AccessGrant(fixture.TenantId, newGrant.GrantId));

        // Assert
        Assert.False(read.IsSuccess);
        Assert.Equal(RequestErrorKind.NotFound, read.Error!.Kind);
        Assert.False(issue.IsSuccess);
        Assert.Equal(RequestErrorKind.NotFound, issue.Error!.Kind);
        Assert.Equal(0UL, retained.CommittedStreamPosition);
    }

    internal sealed class Fixture : IAsyncDisposable
    {
        readonly CassieRepositoryTestDatabase _database;
        public string ConnectionString => _database.ConnectionString;
        public Uuid TenantId { get; } = Uuid.CreateVersion4();
        public Uuid UserId { get; } = Uuid.CreateVersion4();
        public Uuid ArtifactId { get; } = Uuid.CreateVersion4();
        public ServiceProvider Provider { get; }
        public Faults Faults { get; } = new();
        public static DateTimeOffset Now { get; } = new(2026, 10, 8, 18, 0, 0, TimeSpan.Zero);

        Fixture(CassieRepositoryTestDatabase database)
        {
            _database = database;
            var services = new ServiceCollection();
            services.AddCompliance(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
                ["Fitz:ApplicationName"] = "compliance",
                ["Cassie:ConnectionString"] = database.ConnectionString
            }).Build(), developerAuthentication: true);
            var events = new InMemoryEventStore();
            services.AddSingleton<IEventStore>(events);
            services.AddSingleton<IDomainEventReader>(new FaultingReader(events, Faults));
            services.AddSingleton<IKvClient>(new InMemoryKvClient());
            services.AddSingleton<ISourceFactResolver>(provider =>
                new EventStoreSourceFactResolver(provider.GetRequiredService<IDomainEventReader>()));
            services.AddSingleton<TimeProvider>(new Clock());
            Provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        }

        public static async Task<Fixture> CreateAsync(string classification = "restricted")
        {
            var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements);
            Fixture? fixture = null;
            try
            {
                fixture = new Fixture(database);
                await ProgramManagementServices.SeedAsync(fixture.Provider, new Tenant(fixture.TenantId), tenant =>
                {
                    Assert.True(tenant.Register(fixture.UserId, "Artifact test client", "artifact-test").IsSuccess);
                    return tenant.ConfirmSlug("artifact-test");
                });
                await fixture.RunReactorAsync("TenantRbacBootstrap");
                await fixture.DriveAdministratorTransitionsAsync();
                await fixture.ProjectAsync();
                await ProgramManagementServices.SeedAsync(fixture.Provider,
                    new EvidenceArtifact(fixture.TenantId, fixture.ArtifactId), artifact => artifact.Register(
                        new EvidenceArtifactContent("Restricted native evidence", "Source description", "manual", "Native source",
                            Now, new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), classification),
                        new string('a', 64), 42, ActorReference.ForMember(RbacIds.Member(fixture.TenantId, fixture.UserId), "Collector"), Now));
                return fixture;
            }
            catch
            {
                if (fixture is null)
                    await database.DisposeAsync();
                else
                    await fixture.DisposeAsync();
                throw;
            }
        }

        public GrantAccess Grant(Uuid artifactId, Uuid roleId) => new(TenantId, Uuid.CreateVersion4(),
            new AccessGrantProposal(new AccessGrantPrincipal(AccessGrantPrincipalKind.Member, RbacIds.Member(TenantId, UserId)),
                roleId, new AccessGrantScope(AccessGrantScopeKind.SharedResource, artifactId, "evidence_artifact"),
                new AccessGrantSource("manual", "Explicit artifact grant"), Now, null));

        public async Task<Result> DispatchAsync(IRequest request)
        {
            await using var scope = Provider.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(request,
                new RequestDispatchContext(ProgramManagementServices.Actor(UserId),
                    new HttpInvocation("POST", "/test", "/test", "test")));
        }

        public async Task<Result<EvidenceArtifactMetadataView>> ReadAsync(Uuid? tenantId = null, Uuid? artifactId = null,
            RequestInvocation? invocation = null, ClaimsPrincipal? actor = null)
        {
            await using var scope = Provider.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(
                new GetEvidenceArtifactMetadata(tenantId ?? TenantId, artifactId ?? ArtifactId),
                new RequestDispatchContext(actor ?? ProgramManagementServices.Actor(UserId),
                    invocation ?? new HttpInvocation("GET", "/test", "/test", "test")));
        }

        public Task<EvidenceArtifact> HydrateAsync() => ProgramManagementServices.HydrateAsync(Provider,
            new EvidenceArtifact(TenantId, ArtifactId));

        public async Task<Uuid> AllowAsync()
        {
            var request = Grant(ArtifactId, BuiltInRbac.ViewerRoleId(TenantId));
            var result = await DispatchAsync(request);
            Assert.True(result.IsSuccess, result.Error?.Message);
            await ProjectAsync();
            return request.GrantId;
        }

        public Task InspectAsync(EvidenceInspectionOutcome outcome) => ProgramManagementServices.SeedAsync(Provider,
            new EvidenceArtifact(TenantId, ArtifactId), artifact =>
            {
                Assert.Null(artifact.RecordInspection(outcome, Now));
                return Result.Success;
            });

        public async Task RevokeAuthorityAsync(string change, Uuid grant)
        {
            if (change == "revoked")
                Assert.True((await DispatchAsync(new RevokeAccessGrant(TenantId, grant))).IsSuccess);
            else if (change == "permission_removed")
                await RbacPermissionFacts.RevokeAsync(Provider, TenantId, BuiltInRbac.ViewerRoleId(TenantId), RbacPermissions.EvidenceArtifactRead);
            else if (change == "inactive_tenant")
                await ProgramManagementServices.SeedAsync(Provider, new Tenant(TenantId), item => item.Suspend(UserId, "Paused client", Now));
            else
                await ProgramManagementServices.SeedAsync(Provider, new Member(TenantId, UserId), member => change == "suspended"
                    ? member.Suspend(RbacIds.Member(TenantId, UserId), "Administrator", Now, "Suspended member")
                    : member.Deprovision(RbacIds.Member(TenantId, UserId), "Administrator", Now, "Removed member"));
        }

        public async Task<List<DomainEvent>> TenantEventsAsync()
        {
            await using var scope = Provider.CreateAsyncScope();
            var result = new List<DomainEvent>();
            await foreach (var record in scope.ServiceProvider.GetRequiredService<IDomainEventReader>()
                               .ReadAsync(EventStreamPattern.ForPattern(TenantId.ToString()), EventCursor.Start, CancellationToken.None))
                result.Add(record.Event);
            return result;
        }

        public async Task ReplayBootstrapAsync()
        {
            await using var scope = Provider.CreateAsyncScope();
            var checkpoints = scope.ServiceProvider.GetRequiredService<IProjectionCheckpointStore>();
            await checkpoints.SaveAsync(new CheckpointIdentity("TenantRbacBootstrap",
                EventStreamPattern.ForPattern("bdgrz", "tenants")), ProjectionCheckpoint.Start);
            await RunReactorAsync("TenantRbacBootstrap");
            await DriveAdministratorTransitionsAsync();
        }

        /// <summary>Starts and drives the process of every guard admission, as the root-fact reactors do in a worker.</summary>
        public async Task DriveAdministratorTransitionsAsync()
        {
            await using var scope = Provider.CreateAsyncScope();
            var services = scope.ServiceProvider;
            var reaction = services.GetRequiredService<ProcessRootReaction>();
            await foreach (var record in services.GetRequiredService<IDomainEventReader>()
                               .ReadAsync(new TenantManagerGuard(TenantId).Stream, 0))
            {
                if (record.Event is TenantManagerWithdrawalAccepted or TenantManagerRestorationAccepted
                    or TenantManagerSourceMutationAdmitted)
                    Assert.Equal(ProcessState.Completed, (await reaction.StartAsync(AdministratorTransitionProcess.Name,
                        new RecordReactorContext(record), ((ITenantManagerGuardFact)record.Event).Intent, [],
                        "fixture")).State);
            }
        }

        public async Task RunReactorAsync(string name)
        {
            await using var scope = Provider.CreateAsyncScope();
            var services = scope.ServiceProvider;
            var registration = Assert.Single(services.GetServices<WorkloadRegistration>(), item => item.Name == name);
            var reactor = (Reactor)services.GetRequiredService(registration.ComponentType);
            var checkpoints = services.GetRequiredService<IProjectionCheckpointStore>();
            var checkpoint = await checkpoints.LoadAsync(new CheckpointIdentity(reactor.Name, reactor.Pattern));
            var runner = new ReactorRunner(services.GetRequiredService<IDomainEventReader>(),
                services.GetRequiredService<IReactorPrincipalProvider>(), services.GetRequiredService<TimeProvider>());
            while (true)
            {
                var next = await runner.RunAsync(reactor, checkpoint);
                if (next == checkpoint)
                    break;
                checkpoint = next;
            }
        }

        public async Task ProjectAsync()
        {
            foreach (var name in new[] { "TenantMembership", "PermissionProjection", "RoleDirectory", "RolePermissionDirectory", "AccessGrantsV1" })
            {
                await using var scope = Provider.CreateAsyncScope();
                var services = scope.ServiceProvider;
                var registration = Assert.Single(services.GetServices<WorkloadRegistration>(), item => item.Name == name);
                var projector = (Projector)services.GetRequiredService(registration.ComponentType);
                await new ProjectorScenario(new TenantId(TenantId.ToString())).RunAsync(projector);
                var store = name switch
                {
                    "TenantMembership" => (IProjectionStore)services.GetRequiredService<ITenantMembershipDirectoryProjection>(),
                    "PermissionProjection" => services.GetRequiredService<CassiePermissionAuthorizer>(),
                    "RoleDirectory" => (IProjectionStore)services.GetRequiredService<IRoleDirectoryProjection>(),
                    "RolePermissionDirectory" => (IProjectionStore)services.GetRequiredService<IRolePermissionDirectoryProjection>(),
                    _ => (IProjectionStore)services.GetRequiredService<IAccessGrantProjection>()
                };
                var checkpoint = await store.LoadCheckpointAsync(new CheckpointIdentity(projector.Name, projector.Pattern));
                var runner = new ProjectorRunner(services.GetRequiredService<IDomainEventReader>());
                while (true)
                {
                    var next = await runner.RunAsync(projector, checkpoint);
                    if (next == checkpoint)
                        break;
                    checkpoint = next;
                }
            }
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                await Provider.DisposeAsync();
            }
            finally
            {
                await _database.DisposeAsync();
            }
        }
    }

    internal sealed class Faults
    {
        public Func<Task>? OnArtifactRead { get; set; }
        public bool HideArtifactEvents { get; set; }
        public string? RegistrationIdentity { get; set; }
    }

    sealed class FaultingReader(IDomainEventReader inner, Faults faults) : IDomainEventReader
    {
        public async IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamAddress stream, ulong offset,
            [EnumeratorCancellation] CancellationToken ct = default)
        {
            await foreach (var record in inner.ReadAsync(stream, offset, ct))
            {
                if (stream.Area == EvidenceStreams.Area)
                {
                    if (faults.OnArtifactRead is { } mutate)
                    {
                        faults.OnArtifactRead = null;
                        await mutate();
                    }
                    if (faults.HideArtifactEvents)
                        yield break;
                    if (record.Event is EvidenceArtifactRegistered registration && faults.RegistrationIdentity is { } change)
                    {
                        var copy = new EvidenceArtifactRegistered(registration.TenantId, registration.ArtifactId, registration.Content,
                            registration.ContentSha256, registration.ContentLength, registration.Collector, registration.RegisteredAt);
                        copy.AttachMetadata(registration.Metadata with
                        {
                            EventId = change == "event_id" ? Uuid.CreateVersion4() : registration.Metadata.EventId,
                            AggregateId = change == "aggregate_id" ? Uuid.CreateVersion4() : registration.Metadata.AggregateId
                        });
                        yield return record with { Event = copy };
                        continue;
                    }
                }
                yield return record;
            }
        }

        public IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamPattern pattern, EventCursor cursor,
            CancellationToken ct = default) => inner.ReadAsync(pattern, cursor, ct);
    }

    sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Fixture.Now;
    }
}
