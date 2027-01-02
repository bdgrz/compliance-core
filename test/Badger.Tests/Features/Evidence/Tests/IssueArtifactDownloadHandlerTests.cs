using System.Security.Claims;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.Artifacts.Models;
using Badger.Features.Artifacts.Persistence;
using Badger.Features.Artifacts.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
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
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AdvisorCollaboration.Models;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Evidence.Commands;
using Badger.Features.Evidence.Events;
using Badger.Features.Evidence.Handlers;
using Badger.Features.Evidence.Queries;
using Badger.Features.Providers.Projections;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.TechnologyInventory.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Work.Authorizers;
using Badger.Tests;
namespace Badger.Tests.Features.Evidence.Tests;

public sealed class IssueArtifactDownloadHandlerTests
{
    static readonly DateTimeOffset Now = new(2026, 10, 17, 16, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ShouldIssueShortLivedAttributedDeliveryGivenAvailableExactArtifactGrant()
    {
        // Arrange
        await using var fixture = new Fixture();
        var artifactId = await fixture.SeedArtifactAsync(EvidenceInspectionOutcome.Clean);
        var request = new IssueArtifactDownload(fixture.TenantId, artifactId, "Type I audit review");
        var handler = fixture.Handler();

        // Act
        var result = await handler.HandleAsync(fixture.Context(request), CancellationToken.None);
        var retained = await fixture.Reader.HydrateAsync(new EvidenceArtifact(fixture.TenantId, artifactId), TestContext.Current.CancellationToken);
        var issued = Assert.Single(await fixture.DownloadsAsync());

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(Now.AddMinutes(5), result.Value.ExpiresAt);
        Assert.StartsWith("urn:bdgrz:artifact-delivery:", result.Value.Location.ToString());
        Assert.Equal(2, retained.Revision);
        Assert.Equal(2UL, retained.CommittedStreamPosition);
        Assert.Equal(2, issued.Revision);
        Assert.Equal(fixture.TenantId, issued.TenantId);
        Assert.Equal(artifactId, issued.ArtifactId);
        Assert.Equal("Type I audit review", issued.Purpose);
        Assert.Equal(ActorReference.ForMember(RbacIds.Member(fixture.TenantId, fixture.UserId),
            "lead@example.test"), issued.IssuedBy);
    }

    [Fact]
    public async Task ShouldRecordOneReceiptGivenSameRequestIssuedTwice()
    {
        // Arrange
        await using var fixture = new Fixture();
        var artifactId = await fixture.SeedArtifactAsync(EvidenceInspectionOutcome.Clean);
        var context = fixture.Context(new IssueArtifactDownload(fixture.TenantId, artifactId, "Type I audit review"));

        // Act
        var first = await fixture.Handler().HandleAsync(context, CancellationToken.None);
        var retry = await fixture.Handler().HandleAsync(context, CancellationToken.None);

        // Assert
        Assert.True(first.IsSuccess, first.Error?.Message);
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.Single(await fixture.DownloadsAsync());
    }

    [Theory]
    [InlineData(EvidenceInspectionOutcome.Malware)]
    [InlineData(EvidenceInspectionOutcome.SecretDetected)]
    public async Task ShouldRefuseDeliveryWithoutAppendGivenUnavailableArtifact(EvidenceInspectionOutcome outcome)
    {
        // Arrange
        await using var fixture = new Fixture();
        var artifactId = await fixture.SeedArtifactAsync(outcome);
        var request = new IssueArtifactDownload(fixture.TenantId, artifactId, "Type I audit review");

        // Act
        var result = await fixture.Handler().HandleAsync(fixture.Context(request), CancellationToken.None);
        var retained = await fixture.Reader.HydrateAsync(new EvidenceArtifact(fixture.TenantId, artifactId), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Empty(await fixture.DownloadsAsync());
        Assert.Equal(2, retained.Revision);
        Assert.Equal(2UL, retained.CommittedStreamPosition);
    }

    [Fact]
    public async Task ShouldRequirePersonalHttpInvocationGivenDownloadRequest()
    {
        // Arrange
        await using var fixture = new Fixture();
        var artifactId = await fixture.SeedArtifactAsync(EvidenceInspectionOutcome.Clean);
        var request = new IssueArtifactDownload(fixture.TenantId, artifactId, "Type I audit review");
        var context = new Cntryl.Portia.RequestContext<IssueArtifactDownload>(request,
            new RequestDispatchContext(RequestActor.System, new HttpInvocation("POST", "/test", "/test", "test")));

        // Act
        var result = await fixture.Handler().HandleAsync(context, CancellationToken.None);
        var retained = await fixture.Reader.HydrateAsync(new EvidenceArtifact(fixture.TenantId, artifactId), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
        Assert.Equal(2UL, retained.CommittedStreamPosition);
    }

    [Fact]
    public async Task ShouldRequireSeparateArtifactGrantGivenKnownContentIdentity()
    {
        // Arrange
        await using var fixture = new Fixture(allow: false);
        var artifactId = await fixture.SeedArtifactAsync(EvidenceInspectionOutcome.Clean);
        var request = new IssueArtifactDownload(fixture.TenantId, artifactId, "Type I audit review");

        // Act
        var result = await fixture.Handler().HandleAsync(fixture.Context(request), CancellationToken.None);
        var retained = await fixture.Reader.HydrateAsync(new EvidenceArtifact(fixture.TenantId, artifactId), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, result.Error?.Kind);
        Assert.Equal(2UL, retained.CommittedStreamPosition);
    }

    [Fact]
    public async Task ShouldIssueSelectedEvidenceDownloadGivenActiveAdvisorHandoff()
    {
        // Arrange
        await using var fixture = new Fixture(allow: false);
        var artifactId = await fixture.SeedArtifactAsync(EvidenceInspectionOutcome.Clean);
        var metadata = await new EvidenceArtifactMetadataRead(fixture.Reader, fixture.Events)
            .GetAsync(fixture.TenantId, artifactId, CancellationToken.None);
        Assert.True(metadata.IsSuccess, metadata.Error?.Message);
        var selected = AdvisorRecordVersion.EvidenceArtifact(artifactId, revision: 2,
            metadata.Value.SourcePosition, metadata.Value.ContentSha256, Uuid.CreateVersion4());
        var request = new IssueArtifactDownload(fixture.TenantId, artifactId,
            "Advisor review")
        {
            ProgramId = Uuid.CreateVersion4(),
            AdvisorHandoffId = Uuid.CreateVersion4(),
            SelectedSource = selected,
        };
        var sharedAccess = new EvidenceArtifactDownloadAccess(new FixedArtifactPermission(false),
            new FixedAdvisorSourceAuthorization(allow: true),
            new FixedCurrentSourceResolver());

        // Act
        var result = await fixture.Handler(sharedAccess).HandleAsync(fixture.Context(request),
            CancellationToken.None);
        var retained = await fixture.Reader.HydrateAsync(new EvidenceArtifact(fixture.TenantId,
            artifactId), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(2, retained.Revision);
        Assert.Single(await fixture.DownloadsAsync());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldRequireRetainedSourceAfterHandoffAuthorityGivenPreviouslySelectedEvidence(bool handoffAllowed)
    {
        // Arrange
        await using var fixture = new Fixture(allow: false);
        var artifactId = await fixture.SeedArtifactAsync(EvidenceInspectionOutcome.Clean);
        var metadata = await new EvidenceArtifactMetadataRead(fixture.Reader, fixture.Events)
            .GetAsync(fixture.TenantId, artifactId, CancellationToken.None);
        Assert.True(metadata.IsSuccess, metadata.Error?.Message);
        var request = new IssueArtifactDownload(fixture.TenantId, artifactId, "Retained advisor review")
        {
            ProgramId = Uuid.CreateVersion4(),
            AdvisorHandoffId = Uuid.CreateVersion4(),
            SelectedSource = AdvisorRecordVersion.EvidenceArtifact(artifactId, 2,
                metadata.Value.SourcePosition, metadata.Value.ContentSha256, Uuid.CreateVersion4()),
        };
        var sources = new RetainedSourceResolver();
        var access = new EvidenceArtifactDownloadAccess(new FixedArtifactPermission(false),
            new FixedAdvisorSourceAuthorization(handoffAllowed), sources);

        // Act
        var result = await fixture.Handler(access).HandleAsync(fixture.Context(request), CancellationToken.None);
        var retained = await fixture.Reader.HydrateAsync(new EvidenceArtifact(fixture.TenantId, artifactId), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(handoffAllowed, result.IsSuccess);
        Assert.Equal(0, sources.CurrentCalls);
        Assert.Equal(handoffAllowed, sources.RetainedCalls > 0);
        Assert.Equal(2UL, retained.CommittedStreamPosition);
        Assert.Equal(handoffAllowed ? 1 : 0, (await fixture.DownloadsAsync()).Count);
        if (!handoffAllowed)
            Assert.Equal(RequestErrorKind.NotFound, result.Error?.Kind);
    }

    sealed class Fixture : IAsyncDisposable
    {
        readonly ServiceProvider _provider;
        readonly AsyncServiceScope _scope;
        readonly LocalArtifactContentStore _store;
        readonly string _root = Path.Combine(Path.GetTempPath(), $"bdgrz-evidence-download-{Guid.NewGuid():N}");
        public Uuid TenantId { get; } = Uuid.CreateVersion4();
        public Uuid UserId { get; } = Uuid.CreateVersion4();
        public TimeProvider Clock { get; } = new FixedTimeProvider(Now);
        public IAggregateReader Reader { get; }
        public IAggregateWriter Writer { get; }
        public IAggregateExecutor Executor { get; }
        public IDomainEventReader Events { get; }
        public EvidenceArtifactDownloadAccess Access { get; }
        ClaimsPrincipal Actor => new(new ClaimsIdentity(
            [new Claim("iss", "bdgrz"), new Claim("sub", UserId.ToString()),
                new Claim("email", "lead@example.test")], "BdgrzSession"));

        public Fixture(bool allow = true)
        {
            var services = new ServiceCollection();
            var events = new InMemoryEventStore();
            services.AddSingleton<IEventStore>(events);
            services.AddSingleton<IDomainEventReader>(events);
            services.AddPortia();
            _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            _scope = _provider.CreateAsyncScope();
            Reader = _scope.ServiceProvider.GetRequiredService<IAggregateReader>();
            Writer = _scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
            Executor = _scope.ServiceProvider.GetRequiredService<IAggregateExecutor>();
            Events = _scope.ServiceProvider.GetRequiredService<IDomainEventReader>();
            _store = new LocalArtifactContentStore(new ArtifactContentStoreOptions(_root, new byte[32],
                ArtifactContentLimits.MaxContentLength), Clock);
            Access = new(new FixedArtifactPermission(allow));
        }

        public IssueArtifactDownloadHandler Handler(EvidenceArtifactDownloadAccess? access = null) => new(access ?? Access,
                new EvidenceArtifactMetadataRead(Reader, Events), _store, Executor, Clock);

        public Cntryl.Portia.RequestContext<T> Context<T>(T request) where T : IRequestBase => new(request,
            new RequestDispatchContext(Actor, new HttpInvocation("POST", "/v1/evidence/downloads",
                "/v1/evidence/downloads", "evidence-download-test")));

        public async Task<Uuid> SeedArtifactAsync(EvidenceInspectionOutcome outcome)
        {
            var bytes = "verified evidence"u8.ToArray();
            var stored = await _store.StoreIfAbsentAsync(TenantId, new MemoryStream(bytes));
            var artifactId = EvidenceIntake.IdFor(TenantId, stored.Content.Sha256);
            var artifact = new EvidenceArtifact(TenantId, artifactId);
            Assert.True(artifact.Register(new EvidenceArtifactContent("Audit evidence", null, "document",
                    "Manual upload", Now.AddMinutes(-2), new DateOnly(2025, 1, 1),
                    new DateOnly(2025, 12, 31), "restricted"),
                stored.Content.Sha256, stored.Content.Length,
                ActorReference.ForMember(RbacIds.Member(TenantId, UserId), "Collector"),
                Now.AddMinutes(-2)).IsSuccess);
            Assert.Null(artifact.RecordInspection(outcome, Now.AddMinutes(-1)));
            await Writer.SaveAsync(artifact, Context(new GetEvidenceArtifactMetadata(TenantId, artifactId)));
            if (outcome == EvidenceInspectionOutcome.Malware)
                Assert.True(await _store.QuarantineAsync(stored.Content));
            if (outcome is EvidenceInspectionOutcome.SecretDetected or EvidenceInspectionOutcome.Invalid)
                Assert.Equal(ArtifactDeletionResult.Deleted, await _store.DeleteAsync(stored.Content));
            return artifactId;
        }

        public async Task<IReadOnlyList<EvidenceArtifactDownloadIssued>> DownloadsAsync()
        {
            var list = new List<EvidenceArtifactDownloadIssued>();
            await foreach (var record in Events.ReadAsync(EventStreamPattern.ForPattern(TenantId.ToString(),
                               ArtifactDownloadGrant.Area), EventCursor.Start, CancellationToken.None))
                list.Add(Assert.IsType<EvidenceArtifactDownloadIssued>(record.Event));
            return list;
        }

        public async ValueTask DisposeAsync()
        {
            await _scope.DisposeAsync();
            await _provider.DisposeAsync();
            if (Directory.Exists(_root))
                Directory.Delete(_root, recursive: true);
        }
    }

    sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    sealed class FixedArtifactPermission(bool allow) : IAccessGrantScopePermissionAuthorizer
    {
        readonly bool _allow = allow;

        public ValueTask<bool> IsAllowedAsync(Uuid tenantId, Uuid userId, Uuid memberId, Uuid programId,
            string permission, CancellationToken ct = default) => ValueTask.FromResult(_allow);

        public ValueTask<ProgramAccessVisibility> GetProgramVisibilityAsync(Uuid tenantId, Uuid userId,
            Uuid memberId, string permission, CancellationToken ct = default) =>
            ValueTask.FromResult(new ProgramAccessVisibility(_allow, new HashSet<Uuid>()));

        public ValueTask<bool> IsAllowedAtAnyScopeAsync(Uuid tenantId, Uuid userId, Uuid memberId,
            IReadOnlyCollection<AccessGrantScope> scopes, string permission, CancellationToken ct = default) =>
            ValueTask.FromResult(_allow && tenantId != Uuid.Empty && userId != Uuid.Empty &&
                memberId == RbacIds.Member(tenantId, userId) && scopes.Count == 1 &&
                scopes.Single() is
                {
                    Kind: AccessGrantScopeKind.SharedResource,
                    ResourceType: EvidenceArtifactResourceTypes.Artifact,
                    Id: var id
                } && id != Uuid.Empty &&
                permission == RbacPermissions.EvidenceArtifactRead);

        public ValueTask<bool> IsAllowedAtAnyApplicationInventoryScopeAsync(Uuid tenantId, Uuid userId,
            Uuid memberId, string permission, CancellationToken ct = default) => ValueTask.FromResult(_allow);
    }

    sealed class FixedAdvisorSourceAuthorization(bool allow) : IAdvisorSharedSourceAuthorization
    {
        public ValueTask<bool> CanReadSelectedSourceAsync(Uuid tenantId, Uuid programId,
            Uuid handoffId, AdvisorRecordVersion sourceVersion, Uuid userId,
            CancellationToken ct = default) => ValueTask.FromResult(allow);
    }

    sealed class RetainedSourceResolver : IAdvisorRecordVersionResolver
    {
        public int CurrentCalls { get; private set; }
        public int RetainedCalls { get; private set; }

        public ValueTask<Result> RequireCurrentAsync(Uuid tenantId, Uuid programId,
            IReadOnlyList<AdvisorRecordVersion> selection, CancellationToken ct = default)
        {
            CurrentCalls++;
            return ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The support was withdrawn after the handoff selected it.")));
        }

        public ValueTask<Result> RequireRetainedAsync(Uuid tenantId, Uuid programId,
            IReadOnlyList<AdvisorRecordVersion> selection, CancellationToken ct = default)
        {
            RetainedCalls++;
            return ValueTask.FromResult(Result.Success);
        }
    }

    sealed class FixedCurrentSourceResolver : IAdvisorRecordVersionResolver
    {
        public ValueTask<Result> RequireCurrentAsync(Uuid tenantId, Uuid programId,
            IReadOnlyList<AdvisorRecordVersion> selection, CancellationToken ct = default) =>
            ValueTask.FromResult(Result.Success);
    }
}
