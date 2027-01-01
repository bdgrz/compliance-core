using Badger.Features.Boundaries.Projections;
using System.Security.Claims;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Readers;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Boundaries.Services;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Services;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.Boundaries.Handlers;
using Badger.Features.Boundaries.Models;
using Badger.Features.Boundaries.Queries;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Responsibilities.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Boundaries.Tests;

[Trait("Category", "CassieIntegration")]
public sealed class BoundaryConsumerAuthorityTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldClassifySourceFailureGivenCompactBoundaryRead(bool unavailable)
    {
        // Arrange
        await using var native = new BoundaryProjectionScenario();
        var tenant = Uuid.CreateVersion4();
        var id = Uuid.CreateVersion4();
        var rules = new BoundaryRules(tenant, id);
        Assert.True(rules.Create(Uuid.CreateVersion4(), Uuid.CreateVersion5(id, "draft-1"),
            new BoundaryContent("Verified source", "readiness", ["security"], []), Uuid.CreateVersion4(), "Author", DateTimeOffset.UtcNow).IsSuccess);
        var facts = await native.PublishAsync(rules);
        var fault = new FaultingContent(native.Content, unavailable);
        var sources = new BoundaryReader(native.Reader, native.Events, fault);
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieBoundarySchema.Statements, ct: TestContext.Current.CancellationToken);
        await using var directory = new CassieBoundaryDirectory(database.Database, sources);
        await native.ProjectAsync(directory, directory.ApplyAsync, CassieBoundaryDirectory.ProjectorName, tenant, facts);
        var handler = new GetBoundaryHandler(directory, sources);

        // Act
        var result = await handler.HandleAsync(new RequestContext<GetBoundary>(new GetBoundary(tenant, id), new ClaimsPrincipal()), CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal(unavailable, result.Error?.IsTransient);
        Assert.True(fault.ReadAttempted);
    }

    [Fact]
    public async Task ShouldUseNativeContentGivenForgedImpactDiscoveryBody()
    {
        // Arrange
        await using var native = new BoundaryProjectionScenario();
        var tenant = Uuid.CreateVersion4();
        var id = Uuid.CreateVersion4();
        var rules = new BoundaryRules(tenant, id);
        Assert.True(rules.Create(Uuid.CreateVersion4(), Uuid.CreateVersion5(id, "draft-1"),
            new BoundaryContent("Verified source", "readiness", ["security"], []), Uuid.CreateVersion4(), "Author", DateTimeOffset.UtcNow).IsSuccess);
        await native.PublishAsync(rules);
        var exact = (await native.Boundaries.ReadAsync(tenant, id, TestContext.Current.CancellationToken)).ToView()!;
        var discovered = exact with { Draft = exact.Draft! with { Content = exact.Draft.Content with { Statement = "Forged discovery body" } } };
        var service = new BoundaryImpactService(new Discovery(discovered), native.Boundaries, [new ProgramBoundaryImpactContributor()]);

        // Act
        var result = await service.PreviewAsync(new PreviewBoundaryImpact(tenant, id, exact.Draft!.VersionId, 1), CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal("Verified source", Assert.Single(result.Value.Changes, change => change.Field == "statement").ProposedValue);
    }

    [Fact]
    public async Task ShouldExcludeNativeAuthorGivenForgedWorkDiscoveryAuthor()
    {
        // Arrange
        await using var native = new BoundaryProjectionScenario();
        var tenant = Uuid.CreateVersion4();
        var id = Uuid.CreateVersion4();
        var version = Uuid.CreateVersion5(id, "draft-1");
        var author = Uuid.CreateVersion4();
        var now = DateTimeOffset.UtcNow;
        var rules = new BoundaryRules(tenant, id);
        Assert.True(rules.Create(Uuid.CreateVersion4(), version,
            new BoundaryContent("Verified source", "readiness", ["security"], []), author, "Author", now).IsSuccess);
        Assert.Null(rules.AssignResponsibility(new ResponsibilityScope("boundary", id, version, 1), Uuid.CreateVersion4(), author,
            ResponsibilityType.AssignedReviewer, Uuid.CreateVersion4(), "Administrator", now, now, null, []));
        await native.PublishAsync(rules);
        var exact = (await native.Boundaries.ReadAsync(tenant, id, TestContext.Current.CancellationToken)).ToView()!;
        var discovered = exact with { Draft = exact.Draft! with { AuthorMemberId = Uuid.CreateVersion4() } };

        // Act
        var result = await BoundaryDecisionWork.LoadAsync(native.Boundaries, new Discovery(discovered), tenant, rules.ProgramId, now, null, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Empty(result.Value);
    }

    sealed class FaultingContent(IImmutableContentStore inner, bool unavailable) : IImmutableContentStore
    {
        public bool ReadAttempted { get; private set; }
        public Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid contentId, string schema, string mediaType,
            ReadOnlyMemory<byte> bytes, CancellationToken ct = default) => inner.WriteVerifiedAsync(realm, contentId, schema, mediaType, bytes, ct);
        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference, CancellationToken ct = default)
        {
            ReadAttempted = true;
            return Task.FromException<ReadOnlyMemory<byte>>(unavailable
                ? new ImmutableContentUnavailableException("The exact native source body is not visible yet.")
                : new ImmutableContentIntegrityException("The exact native source body is corrupt."));
        }
    }

    sealed class Discovery(BoundaryView view) : IBoundaryDirectoryReader
    {
        public ValueTask<BoundaryView?> GetAsync(Uuid tenantId, Uuid boundaryId, CancellationToken ct = default) => ValueTask.FromResult<BoundaryView?>(view);
        public ValueTask<Page<BoundaryView>> ListProgramAsync(Uuid tenantId, Uuid programId, int limit, string? cursor, CancellationToken ct = default) => ValueTask.FromResult(new Page<BoundaryView>([view], null));
        public ValueTask<BoundaryVersionView?> GetVersionAsync(Uuid tenantId, Uuid boundaryId, Uuid versionId, CancellationToken ct = default) => throw new NotSupportedException();
        public ValueTask<Page<BoundaryVersionView>?> ListVersionsAsync(Uuid tenantId, Uuid boundaryId, int limit, string? cursor, CancellationToken ct = default) => throw new NotSupportedException();
        public ValueTask<BoundaryVersionView?> GetEffectiveVersionAsync(Uuid tenantId, Uuid boundaryId, DateOnly effectiveOn, CancellationToken ct = default) => throw new NotSupportedException();
        public ValueTask<BoundaryDecisionView?> GetDecisionAsync(Uuid tenantId, Uuid boundaryId, Uuid decisionId, CancellationToken ct = default) => throw new NotSupportedException();
        public ValueTask<Page<BoundaryDecisionView>?> ListDecisionsAsync(Uuid tenantId, Uuid boundaryId, int limit, string? cursor, CancellationToken ct = default) => throw new NotSupportedException();
        public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId, CancellationToken ct = default) => ValueTask.FromResult(ProjectionCheckpoint.Start);
    }
}
