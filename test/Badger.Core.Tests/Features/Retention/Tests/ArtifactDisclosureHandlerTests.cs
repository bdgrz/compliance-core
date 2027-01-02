using System.Security.Claims;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Retention.Services;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Events;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Evidence.Authorizers;
using Badger.Features.Evidence.Commands;
using Badger.Features.Evidence.Handlers;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Retention.Aggregates;
using Badger.Features.Retention.Authorizers;
using Badger.Features.Retention.Commands;
using Badger.Features.Retention.Handlers;
using Badger.Features.Retention.Models;
using Badger.Features.Retention.Queries;
using Badger.Features.Retention.Reactors;
using Badger.Features.Versioning.Services;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Tests;
namespace Badger.Tests.Features.Retention.Tests;

public sealed class ArtifactDisclosureHandlerTests
{
    static readonly DateTimeOffset Now = new(2026, 10, 17, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ShouldRequestDisclosureGivenCurrentAvailableClassifiedArtifact()
    {
        // Arrange
        await using var fixture = new Fixture();
        var artifactId = await fixture.ArtifactAsync();
        var request = new ApproveArtifactDisclosure(fixture.TenantId, Uuid.CreateVersion4(), artifactId,
            "External auditor", "Type I report", 2, "Approved evidence package");
        var handler = new ApproveArtifactDisclosureHandler(fixture.Access, fixture.Executor,
            fixture.Reader, fixture.Clock);

        // Act
        var result = await handler.HandleAsync(fixture.Context(request), CancellationToken.None);
        var retained = await fixture.Reader.HydrateAsync(new ArtifactDisclosure(fixture.TenantId,
            request.DisclosureId), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal("requested", retained.Current!.Status);
        Assert.Equal(artifactId, retained.Current.ArtifactId);
        Assert.Equal("restricted", retained.Current.HandlingClass);
        Assert.Equal(1, retained.Current.HandlingPolicyRevision);
        Assert.Equal(2UL, retained.Current.ApprovedSourcePosition);
    }

    [Theory]
    [InlineData("stale_revision")]
    [InlineData("not_available")]
    [InlineData("missing_policy")]
    public async Task ShouldAppendNoDisclosureGivenUnapprovedArtifactSource(string change)
    {
        // Arrange
        await using var fixture = new Fixture();
        var artifactId = await fixture.ArtifactAsync(available: change != "not_available",
            assignPolicy: change != "missing_policy");
        var revision = change == "stale_revision" ? 1 : 2;
        var request = new ApproveArtifactDisclosure(fixture.TenantId, Uuid.CreateVersion4(), artifactId,
            "External auditor", "Type I report", revision, "Approved evidence package");
        var handler = new ApproveArtifactDisclosureHandler(fixture.Access, fixture.Executor,
            fixture.Reader, fixture.Clock);

        // Act
        var result = await handler.HandleAsync(fixture.Context(request), CancellationToken.None);
        var retained = await fixture.Reader.HydrateAsync(new ArtifactDisclosure(fixture.TenantId,
            request.DisclosureId), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal(0, retained.Revision);
        Assert.Equal(0UL, retained.CommittedStreamPosition);
    }

    [Fact]
    public async Task ShouldDeliverAndRevokeAtExpectedDisclosureRevisionGivenCurrentSource()
    {
        // Arrange
        await using var fixture = new Fixture();
        var artifactId = await fixture.ArtifactAsync();
        var disclosureId = Uuid.CreateVersion4();
        var approve = new ApproveArtifactDisclosure(fixture.TenantId, disclosureId, artifactId,
            "External auditor", "Type I report", 2, "Approved evidence package");
        Assert.True((await new ApproveArtifactDisclosureHandler(fixture.Access, fixture.Executor, fixture.Reader,
            fixture.Clock).HandleAsync(fixture.Context(approve), CancellationToken.None)).IsSuccess);
        await fixture.RunReleaseReactorAsync();
        var deliver = new RecordArtifactDisclosureDelivery(fixture.TenantId, disclosureId, artifactId,
            2, Now, "receipt-2026-10");
        var deliveryHandler = new RecordArtifactDisclosureDeliveryHandler(fixture.Access, fixture.Executor,
            fixture.Reader, fixture.Clock);

        // Act
        var delivered = await deliveryHandler.HandleAsync(fixture.Context(deliver), CancellationToken.None);
        var retry = await deliveryHandler.HandleAsync(fixture.Context(deliver), CancellationToken.None);
        var staleRevoke = await new RevokeArtifactDisclosureHandler(fixture.Access, fixture.Executor, fixture.Reader,
            fixture.Clock).HandleAsync(fixture.Context(new RevokeArtifactDisclosure(fixture.TenantId,
                disclosureId, artifactId, 2, "External access ended")), CancellationToken.None);
        var revoked = await new RevokeArtifactDisclosureHandler(fixture.Access, fixture.Executor, fixture.Reader,
            fixture.Clock).HandleAsync(fixture.Context(new RevokeArtifactDisclosure(fixture.TenantId,
                disclosureId, artifactId, 3, "External access ended")), CancellationToken.None);
        var retained = await fixture.Reader.HydrateAsync(new ArtifactDisclosure(fixture.TenantId, disclosureId), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(delivered.IsSuccess, delivered.Error?.Message);
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.Equal(RequestErrorKind.Conflict, staleRevoke.Error?.Kind);
        Assert.True(revoked.IsSuccess, revoked.Error?.Message);
        Assert.Equal("revoked", retained.Current!.Status);
        Assert.Equal("receipt-2026-10", retained.Current.Delivery!.DeliveryReference);
        Assert.False(retained.Current.DownloadedCopiesRecallable);
        Assert.Equal(4, retained.Revision);
        Assert.Equal(4UL, retained.CommittedStreamPosition);
    }

    [Fact]
    public async Task ShouldApproveDisclosureOnceGivenArtifactOwnerReleasesIt()
    {
        // Arrange
        await using var fixture = new Fixture();
        var artifactId = await fixture.ArtifactAsync();
        var request = await fixture.RequestAsync(artifactId);

        // Act
        await fixture.RunReleaseReactorAsync();
        await fixture.RunReleaseReactorAsync();
        var disclosure = await fixture.DisclosureAsync(request.DisclosureId);
        var artifact = await fixture.Reader.HydrateAsync(new EvidenceArtifact(fixture.TenantId, artifactId),
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("approved", disclosure.Current!.Status);
        Assert.Equal(2, disclosure.Revision);
        Assert.Equal(3, artifact.Revision);
    }

    [Fact]
    public async Task ShouldRefuseDisclosureGivenReclassificationCommittedAfterRequest()
    {
        // Arrange
        await using var fixture = new Fixture();
        var artifactId = await fixture.ArtifactAsync();
        var request = await fixture.RequestAsync(artifactId);
        await fixture.ReclassifyAsync(artifactId);

        // Act
        await fixture.RunReleaseReactorAsync();
        var disclosure = await fixture.DisclosureAsync(request.DisclosureId);
        var artifact = await fixture.Reader.HydrateAsync(new EvidenceArtifact(fixture.TenantId, artifactId),
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("refused", disclosure.Current!.Status);
        Assert.Equal(2, disclosure.Revision);
        Assert.Equal(3, artifact.Revision);
    }

    [Fact]
    public async Task ShouldConfirmOriginalRequestGivenRetryAfterArtifactChanged()
    {
        // Arrange
        await using var fixture = new Fixture();
        var artifactId = await fixture.ArtifactAsync();
        var request = await fixture.RequestAsync(artifactId);
        await fixture.ReclassifyAsync(artifactId);
        var handler = new ApproveArtifactDisclosureHandler(fixture.Access, fixture.Executor,
            fixture.Reader, fixture.Clock);

        // Act
        var retry = await handler.HandleAsync(fixture.Context(request), CancellationToken.None);
        var changed = await handler.HandleAsync(fixture.Context(request with { Recipient = "Someone else" }),
            CancellationToken.None);
        var disclosure = await fixture.DisclosureAsync(request.DisclosureId);

        // Assert
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.Equal(RequestErrorKind.Conflict, changed.Error?.Kind);
        Assert.Equal(1, disclosure.Revision);
    }

    [Fact]
    public async Task ShouldRecordNothingGivenPersonalActorDecidesReleaseOrOutcome()
    {
        // Arrange
        await using var fixture = new Fixture();
        var artifactId = await fixture.ArtifactAsync();
        var request = await fixture.RequestAsync(artifactId);

        // Act
        var release = await new ReleaseArtifactForDisclosureHandler(fixture.Executor, fixture.Clock).HandleAsync(
            fixture.Context(new ReleaseArtifactForDisclosure(fixture.TenantId, artifactId, request.DisclosureId, 2)),
            CancellationToken.None);
        var decision = await new RecordArtifactDisclosureDecisionHandler(fixture.Executor, fixture.Clock).HandleAsync(
            fixture.Context(new RecordArtifactDisclosureDecision(fixture.TenantId, request.DisclosureId, true, null)),
            CancellationToken.None);
        var disclosure = await fixture.DisclosureAsync(request.DisclosureId);
        var artifact = await fixture.Reader.HydrateAsync(new EvidenceArtifact(fixture.TenantId, artifactId),
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, release.Error?.Kind);
        Assert.Equal(RequestErrorKind.Forbidden, decision.Error?.Kind);
        Assert.Equal(1, disclosure.Revision);
        Assert.Equal(2, artifact.Revision);
    }

    [Fact]
    public async Task ShouldRequirePersonalHttpActorGivenDisclosureDecision()
    {
        // Arrange
        await using var fixture = new Fixture();
        var artifactId = await fixture.ArtifactAsync();
        var request = new ApproveArtifactDisclosure(fixture.TenantId, Uuid.CreateVersion4(), artifactId,
            "External auditor", "Type I report", 2, "Approved evidence package");
        var context = new Cntryl.Portia.RequestContext<ApproveArtifactDisclosure>(request,
            new RequestDispatchContext(RequestActor.System, new HttpInvocation("POST", "/test", "/test", "test")));

        // Act
        var result = await new ApproveArtifactDisclosureHandler(fixture.Access, fixture.Executor, fixture.Reader,
            fixture.Clock).HandleAsync(context, CancellationToken.None);
        var retained = await fixture.Reader.HydrateAsync(new ArtifactDisclosure(fixture.TenantId,
            request.DisclosureId), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
        Assert.Equal(0UL, retained.CommittedStreamPosition);
    }

    [Fact]
    public async Task ShouldDenyDisclosureGivenArtifactReadWithoutSeparateDisclosureGrant()
    {
        // Arrange
        await using var fixture = new Fixture(disclosureAllowed: false);
        var artifactId = await fixture.ArtifactAsync();
        var request = new ApproveArtifactDisclosure(fixture.TenantId, Uuid.CreateVersion4(), artifactId,
            "External auditor", "Type I report", 2, "Approved evidence package");

        // Act
        var result = await new ApproveArtifactDisclosureHandler(fixture.Access, fixture.Executor,
            fixture.Reader, fixture.Clock).HandleAsync(fixture.Context(request), CancellationToken.None);
        var retained = await fixture.Reader.HydrateAsync(new ArtifactDisclosure(fixture.TenantId,
            request.DisclosureId), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
        Assert.Equal(0UL, retained.CommittedStreamPosition);
    }

    sealed class Fixture : IAsyncDisposable
    {
        const string Sha = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        readonly ServiceProvider _provider;
        readonly AsyncServiceScope _scope;
        readonly Uuid _userId = Uuid.CreateVersion4();
        readonly InMemoryEventStore _events = new();
        public Uuid TenantId { get; } = Uuid.CreateVersion4();
        public TimeProvider Clock { get; } = new FixedTimeProvider(Now);
        public ArtifactDisclosureAccess Access { get; }
        public IAggregateReader Reader { get; }
        public IAggregateExecutor Executor { get; }
        ClaimsPrincipal Actor => new(new ClaimsIdentity(
            [new Claim("iss", "bdgrz"), new Claim("sub", _userId.ToString()),
                new Claim("name", "Compliance lead")], "BdgrzSession"));

        public Fixture(bool disclosureAllowed = true)
        {
            var services = new ServiceCollection();
            services.AddSingleton<IEventStore>(_events);
            services.AddPortia();
            _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            _scope = _provider.CreateAsyncScope();
            Reader = _scope.ServiceProvider.GetRequiredService<IAggregateReader>();
            Executor = _scope.ServiceProvider.GetRequiredService<IAggregateExecutor>();
            Access = new(new AllowDisclosurePermission(disclosureAllowed));
        }

        public Cntryl.Portia.RequestContext<T> Context<T>(T request) where T : IRequestBase => new(request,
            new RequestDispatchContext(Actor, new HttpInvocation("POST", "/v1/disclosures",
                "/v1/disclosures", "artifact-disclosure-test")));

        public async Task<Uuid> ArtifactAsync(bool available = true, bool assignPolicy = true)
        {
            var artifactId = Uuid.CreateVersion4();
            var artifact = new EvidenceArtifact(TenantId, artifactId);
            var content = new EvidenceArtifactContent("SOC 2 evidence", null, "export", "manual", Now,
                new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31), "restricted");
            Assert.True(artifact.Register(content, Sha, 4096,
                ActorReference.ForMember(RbacIds.Member(TenantId, _userId), "Collector"), Now).IsSuccess);
            Assert.Null(artifact.RecordInspection(available ? EvidenceInspectionOutcome.Clean :
                EvidenceInspectionOutcome.Malware, Now.AddMinutes(1)));
            await _scope.ServiceProvider.GetRequiredService<IAggregateWriter>().SaveAsync(artifact,
                Context(new GetArtifactRetention(TenantId, "evidence_artifact", artifactId)));
            if (assignPolicy)
            {
                var source = new ArtifactRetentionSource(TenantId, "evidence_artifact", artifactId, Sha);
                var policy = new EvidenceHandlingPolicy(TenantId, artifactId);
                Assert.True(policy.Assign(new(source, 2, 4096, available ? "available" : "quarantined",
                        "restricted"), 0, "restricted", EvidenceHandlingPolicy.CurrentPolicyVersion,
                    "Reviewed restricted classification", ActorReference.ForMember(
                        RbacIds.Member(TenantId, _userId), "Compliance lead"), Now.AddMinutes(2)).IsSuccess);
                await _scope.ServiceProvider.GetRequiredService<IAggregateWriter>().SaveAsync(policy,
                    Context(new AssignArtifactHandlingPolicy(TenantId, artifactId, 0, "restricted",
                        EvidenceHandlingPolicy.CurrentPolicyVersion, "Reviewed restricted classification")));
            }
            return artifactId;
        }

        public async Task<ApproveArtifactDisclosure> RequestAsync(Uuid artifactId)
        {
            var request = new ApproveArtifactDisclosure(TenantId, Uuid.CreateVersion4(), artifactId,
                "External auditor", "Type I report", 2, "Approved evidence package");
            var result = await new ApproveArtifactDisclosureHandler(Access, Executor, Reader, Clock)
                .HandleAsync(Context(request), TestContext.Current.CancellationToken);
            Assert.True(result.IsSuccess, result.Error?.Message);
            return request;
        }

        public async Task ReclassifyAsync(Uuid artifactId)
        {
            var command = new ChangeArtifactHandlingClass(Uuid.CreateVersion4(), TenantId, artifactId, 2,
                "confidential", "Reviewed again");
            var result = await Executor.ExecuteAsync(new EvidenceArtifact(TenantId, artifactId), artifact =>
                CommandFailureRequestAdapter.ToOutcome(artifact.ChangeHandlingClass(command,
                    ActorReference.ForMember(RbacIds.Member(TenantId, _userId), "Compliance lead"),
                    Now.AddMinutes(3))), Context(command), TestContext.Current.CancellationToken);
            Assert.True(result.IsSuccess, result.Error?.Message);
        }

        public ValueTask<ArtifactDisclosure> DisclosureAsync(Uuid disclosureId) => Reader.HydrateAsync(
            new ArtifactDisclosure(TenantId, disclosureId), TestContext.Current.CancellationToken);

        // Each run starts from the first event, so a second run replays every request it already settled.
        public async Task RunReleaseReactorAsync()
        {
            await using var runner = new ApplicationFixture(builder =>
            {
                builder.Services.AddSingleton<IEventStore>(_events);
                builder.Services.AddSingleton<IDomainEventReader>(_events);
                builder.Services.AddSingleton(Clock);
                builder.AddRequestAuthorizer<ReleaseArtifactForDisclosureAuthorizer>()
                    .AddRequestAuthorizer<RecordArtifactDisclosureDecisionAuthorizer>()
                    .AddRequestHandler<ReleaseArtifactForDisclosureHandler>()
                    .AddRequestHandler<RecordArtifactDisclosureDecisionHandler>()
                    .AddReactor<ArtifactDisclosureReleaseReactor>(ArtifactDisclosureReleaseReactor.WorkloadName,
                        EventStreamPattern.ForPattern(TenantId.ToString(), "artifact-disclosures"));
            });
            await runner.RunProcessorUntilIdleAsync<ArtifactDisclosureReleaseReactor>(
                ct: TestContext.Current.CancellationToken);
        }

        public async ValueTask DisposeAsync()
        {
            await _scope.DisposeAsync();
            await _provider.DisposeAsync();
        }
    }

    sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    sealed class AllowDisclosurePermission(bool disclosureAllowed) : IAccessGrantScopePermissionAuthorizer
    {
        readonly bool _disclosureAllowed = disclosureAllowed;

        public ValueTask<bool> IsAllowedAsync(Uuid tenantId, Uuid userId, Uuid memberId, Uuid programId,
            string permission, CancellationToken ct = default) => ValueTask.FromResult(_disclosureAllowed);

        public ValueTask<ProgramAccessVisibility> GetProgramVisibilityAsync(Uuid tenantId, Uuid userId,
            Uuid memberId, string permission, CancellationToken ct = default) =>
            ValueTask.FromResult(new ProgramAccessVisibility(_disclosureAllowed, new HashSet<Uuid>()));

        public ValueTask<bool> IsAllowedAtAnyScopeAsync(Uuid tenantId, Uuid userId, Uuid memberId,
            IReadOnlyCollection<AccessGrantScope> scopes, string permission, CancellationToken ct = default)
        {
            if (tenantId == Uuid.Empty || userId == Uuid.Empty || memberId == Uuid.Empty || scopes.Count != 1)
                return ValueTask.FromResult(false);
            var scope = scopes.Single();
            var allowed = scope.Kind == AccessGrantScopeKind.SharedResource && scope.Id != Uuid.Empty &&
                scope.ResourceType == EvidenceArtifactResourceTypes.Artifact && permission switch
                {
                    RbacPermissions.EvidenceArtifactRead => true,
                    RbacPermissions.EvidenceArtifactDisclose => _disclosureAllowed,
                    _ => false,
                };
            return ValueTask.FromResult(allowed);
        }

        public ValueTask<bool> IsAllowedAtAnyApplicationInventoryScopeAsync(Uuid tenantId, Uuid userId,
            Uuid memberId, string permission, CancellationToken ct = default) => ValueTask.FromResult(false);
    }
}
