using Cntryl.Portia;
using Bdgrz.Compliance.Tests.Testing;
using Bdgrz.Compliance.Features.AuditPackages.Rules;
using Bdgrz.Compliance.Features.Boundaries.Rules;
using Bdgrz.Compliance.Features.Incidents.Rules;
using Bdgrz.Compliance.Features.Operations.Models;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Programs.Rules;
using Bdgrz.Compliance.Features.Programs.Services;
using Bdgrz.Compliance.Features.Providers.Rules;
using Bdgrz.Compliance.Features.Snapshots.Projections;
using Bdgrz.Compliance.Features.Tenants.Processes;
using Bdgrz.Compliance.Tests.Features.AccessControl.Tests;
using Bdgrz.Compliance.Tests.Features.AccessReviews.Tests;
using Bdgrz.Compliance.Tests.Features.Applications.Tests;
using Bdgrz.Compliance.Tests.Features.AuditPackages.Tests;
using Bdgrz.Compliance.Tests.Features.Boundaries.Tests;
using Bdgrz.Compliance.Tests.Features.Evaluations.Tests;
using Bdgrz.Compliance.Tests.Features.Examinations.Tests;
using Bdgrz.Compliance.Tests.Features.NativeOperations.Tests;
using Bdgrz.Compliance.Tests.Features.Providers.Tests;
using Bdgrz.Compliance.Tests.Features.Risks.Tests;
using Bdgrz.Compliance.Tests.Features.TechnologyInventory.Tests;
using Bdgrz.Compliance.Tests.Features.Tenants.Tests;
using Bdgrz.Compliance.Features.Applications.Aggregates;
using Bdgrz.Compliance.Features.Boundaries.Aggregates;
using Bdgrz.Compliance.Features.Boundaries.Models;
using Bdgrz.Compliance.Features.Boundaries.Queries;
using Bdgrz.Compliance.Features.Boundaries.Readers;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.Programs.Aggregates;
using Bdgrz.Compliance.Features.Programs.Models;
using Bdgrz.Compliance.Features.Programs.Queries;
using Bdgrz.Compliance.Features.Programs.Readers;
using Bdgrz.Compliance.Features.Snapshots.Aggregates;
using Bdgrz.Compliance.Features.Snapshots.Models;
using Bdgrz.Compliance.Features.Snapshots.Queries;
using Bdgrz.Compliance.Features.Snapshots.Readers;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
namespace Bdgrz.Compliance.Tests.Features.Programs.Tests;

public sealed class ProgramResourceScopeResolverTests
{
    [Fact]
    public async Task ShouldHideTenantResourceGivenOwningProgramIsNotInTenant()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var boundaryId = Uuid.CreateVersion4();
        var foreignProgramId = Uuid.CreateVersion4();
        var resolver = new ProgramResourceScopeResolver(new MissingProgramDirectory(),
            new BoundaryDirectory(new BoundaryView(tenantId, boundaryId, foreignProgramId,
                null, null, null)), null!, null!, new SourceReader());

        // Act
        var programId = await resolver.ResolveProgramIdAsync(tenantId,
            new GetBoundary(tenantId, boundaryId), TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(programId);
    }

    [Fact]
    public async Task ShouldResolveProgramScopeGivenSourceCommittedBeforeProjection()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var boundaryId = Uuid.CreateVersion4();
        var sourceRules = new ProgramRules(tenantId, programId);
        var failure = sourceRules.Create("Program", new ProgramPlan(null, null, null, null, null, null),
            Uuid.CreateVersion4(), "Admin", DateTimeOffset.UtcNow);
        Assert.Null(failure);
        await using var programNative = new ProgramNativeFixture();
        var source = await ProgramSeeds.OwnerAsync(programNative.Content, sourceRules);
        var resolver = new ProgramResourceScopeResolver(new MissingProgramDirectory(),
            new BoundaryDirectory(new BoundaryView(tenantId, boundaryId, programId,
                null, null, null)), null!, null!, new SourceReader(source));

        // Act
        var explicitProgram = await resolver.IsTenantProgramAsync(tenantId, programId, TestContext.Current.CancellationToken);
        var resourceProgram = await resolver.ResolveProgramIdAsync(tenantId,
            new GetBoundary(tenantId, boundaryId), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(explicitProgram);
        Assert.Equal(programId, resourceProgram);
    }

    [Fact]
    public async Task ShouldResolveNewResourcesGivenSourceCommittedBeforeProjection()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var actorId = Uuid.CreateVersion4();
        var boundaryId = Uuid.CreateVersion4();
        var serviceId = Uuid.CreateVersion4();
        var snapshotId = Uuid.CreateVersion4();
        var program = await CreatedProgram(tenantId, programId);
        await using var native = new BoundaryProjectionScenario();
        var boundaryRules = new BoundaryRules(tenantId, boundaryId);
        Assert.True(boundaryRules.Create(programId, Uuid.CreateVersion5(boundaryId, "draft-1"),
            new BoundaryContent("System boundary", "readiness", ["security"], []), actorId,
            "Admin", DateTimeOffset.UtcNow).IsSuccess);
        await native.PublishAsync(boundaryRules);
        var boundary = await native.Reader.HydrateAsync(new SystemBoundary(tenantId, boundaryId), TestContext.Current.CancellationToken);
        var serviceRules = new ProductClientServiceRules(tenantId, serviceId);
        Assert.True(serviceRules.Create(programId, "Service", "Purpose", "Owner", actorId,
            "Admin", DateTimeOffset.UtcNow).IsSuccess);
        await using var serviceNative = new ProductClientServiceFixture();
        var service = await ProductClientServiceSeeds.OwnerAsync(serviceNative.Content, serviceRules);
        var manifest = new ProgramScopeManifest(1, tenantId, programId, 1,
            new string('a', 64), Uuid.CreateVersion4(), Uuid.CreateVersion4(),
            new string('b', 64));
        var (json, digest) = SnapshotContentIdentity.Manifest(manifest);
        var snapshot = new ImmutableSnapshot(tenantId, snapshotId);
        Assert.True(snapshot.Freeze(snapshotId, null, programId, manifest, json, digest,
            null, actorId, "Admin", DateTimeOffset.UtcNow).IsSuccess);
        var resolver = new ProgramResourceScopeResolver(new MissingProgramDirectory(),
            new BoundaryDirectory(null), new MissingClientServiceDirectory(),
            new MissingSnapshotDirectory(), new SourceReader(program, boundary, service, snapshot));

        // Act
        var boundaryProgram = await resolver.ResolveProgramIdAsync(tenantId,
            new GetBoundary(tenantId, boundaryId), TestContext.Current.CancellationToken);
        var serviceProgram = await resolver.ResolveProgramIdAsync(tenantId,
            new GetClientService(tenantId, serviceId), TestContext.Current.CancellationToken);
        var snapshotProgram = await resolver.ResolveProgramIdAsync(tenantId,
            new GetSnapshot(tenantId, snapshotId), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(programId, boundaryProgram);
        Assert.Equal(programId, serviceProgram);
        Assert.Equal(programId, snapshotProgram);
    }

    [Fact]
    public async Task ShouldHideForeignSourceGivenSameResourceIdInAnotherTenant()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var foreignTenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var boundaryId = Uuid.CreateVersion4();
        var foreignProgram = await CreatedProgram(foreignTenantId, programId);
        await using var native = new BoundaryProjectionScenario();
        var foreignBoundaryRules = new BoundaryRules(foreignTenantId, boundaryId);
        Assert.True(foreignBoundaryRules.Create(programId, Uuid.CreateVersion5(boundaryId, "draft-1"),
            new BoundaryContent("System boundary", "readiness", ["security"], []),
            Uuid.CreateVersion4(), "Admin", DateTimeOffset.UtcNow).IsSuccess);
        await native.PublishAsync(foreignBoundaryRules);
        var foreignBoundary = await native.Reader.HydrateAsync(new SystemBoundary(foreignTenantId, boundaryId), TestContext.Current.CancellationToken);
        var resolver = new ProgramResourceScopeResolver(new MissingProgramDirectory(),
            new BoundaryDirectory(null), null!, null!,
            new SourceReader(foreignProgram, foreignBoundary));

        // Act
        var programExists = await resolver.IsTenantProgramAsync(tenantId, programId, TestContext.Current.CancellationToken);
        var boundaryProgram = await resolver.ResolveProgramIdAsync(tenantId,
            new GetBoundary(tenantId, boundaryId), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(programExists);
        Assert.Null(boundaryProgram);
    }

    [Fact]
    public async Task ShouldResolveOnlyTenantOwnedApplicationGivenSourceBeforeProjection()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var foreignTenantId = Uuid.CreateVersion4();
        var applicationId = Uuid.CreateVersion4();
        var application = new DeclaredApplication(tenantId, applicationId);
        Assert.True(application.Declare("Application", "Purpose", null,
            Uuid.CreateVersion4(), "Admin", DateTimeOffset.UtcNow).IsSuccess);
        var resolver = new ProgramResourceScopeResolver(new MissingProgramDirectory(),
            null!, null!, null!, new SourceReader(application));

        // Act
        var owned = await resolver.IsTenantApplicationAsync(tenantId, applicationId, TestContext.Current.CancellationToken);
        var foreign = await resolver.IsTenantApplicationAsync(foreignTenantId, applicationId, TestContext.Current.CancellationToken);
        var missing = await resolver.IsTenantApplicationAsync(tenantId, Uuid.CreateVersion4(), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(owned);
        Assert.False(foreign);
        Assert.False(missing);
    }

    static async Task<ComplianceProgram> CreatedProgram(Uuid tenantId, Uuid programId)
    {
        var sourceRules = new ProgramRules(tenantId, programId);
        Assert.Null(sourceRules.Create("Program", new ProgramPlan(null, null, null, null, null, null),
            Uuid.CreateVersion4(), "Admin", DateTimeOffset.UtcNow));
        await using var programNative = new ProgramNativeFixture();
        var source = await ProgramSeeds.OwnerAsync(programNative.Content, sourceRules);
        return source;
    }

    sealed class MissingProgramDirectory : IProgramDirectoryReader
    {
        public ValueTask<ProgramView?> GetAsync(Uuid tenantId, Uuid programId,
            CancellationToken ct = default) => ValueTask.FromResult<ProgramView?>(null);

        public ValueTask<Page<ProgramView>> ListAsync(Uuid tenantId, int limit, string? cursor,
            CancellationToken ct = default) => ValueTask.FromResult(new Page<ProgramView>([], null));

        public ValueTask<Page<ProgramRevisionView>?> ListRevisionsAsync(Uuid tenantId,
            Uuid programId, int limit, string? cursor, CancellationToken ct = default) =>
            ValueTask.FromResult<Page<ProgramRevisionView>?>(null);

        public ValueTask<ProgramRevisionView?> GetRevisionAsync(Uuid tenantId, Uuid programId,
            long revision, CancellationToken ct = default) =>
            ValueTask.FromResult<ProgramRevisionView?>(null);

        public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
            CancellationToken ct = default) => ValueTask.FromResult(ProjectionCheckpoint.Start);
    }

    sealed class BoundaryDirectory(BoundaryView? boundary) : IBoundaryDirectoryReader
    {
        public ValueTask<BoundaryView?> GetAsync(Uuid tenantId, Uuid boundaryId,
            CancellationToken ct = default) => ValueTask.FromResult<BoundaryView?>(boundary);

        public ValueTask<Page<BoundaryView>> ListProgramAsync(Uuid tenantId, Uuid programId,
            int limit, string? cursor, CancellationToken ct = default) =>
            ValueTask.FromResult(new Page<BoundaryView>([], null));

        public ValueTask<BoundaryVersionView?> GetVersionAsync(Uuid tenantId, Uuid boundaryId,
            Uuid versionId, CancellationToken ct = default) =>
            ValueTask.FromResult<BoundaryVersionView?>(null);

        public ValueTask<Page<BoundaryVersionView>?> ListVersionsAsync(Uuid tenantId,
            Uuid boundaryId, int limit, string? cursor, CancellationToken ct = default) =>
            ValueTask.FromResult<Page<BoundaryVersionView>?>(null);

        public ValueTask<BoundaryVersionView?> GetEffectiveVersionAsync(Uuid tenantId,
            Uuid boundaryId, DateOnly effectiveOn, CancellationToken ct = default) =>
            ValueTask.FromResult<BoundaryVersionView?>(null);

        public ValueTask<BoundaryDecisionView?> GetDecisionAsync(Uuid tenantId,
            Uuid boundaryId, Uuid decisionId, CancellationToken ct = default) =>
            ValueTask.FromResult<BoundaryDecisionView?>(null);

        public ValueTask<Page<BoundaryDecisionView>?> ListDecisionsAsync(Uuid tenantId,
            Uuid boundaryId, int limit, string? cursor, CancellationToken ct = default) =>
            ValueTask.FromResult<Page<BoundaryDecisionView>?>(null);

        public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
            CancellationToken ct = default) => ValueTask.FromResult(ProjectionCheckpoint.Start);
    }

    sealed class MissingClientServiceDirectory : IClientServiceDirectoryReader
    {
        public ValueTask<ClientServiceView?> GetAsync(Uuid tenantId, Uuid serviceId,
            CancellationToken ct = default) => ValueTask.FromResult<ClientServiceView?>(null);

        public ValueTask<Page<ClientServiceView>> ListAsync(Uuid tenantId, int limit,
            string? cursor, CancellationToken ct = default) =>
            ValueTask.FromResult(new Page<ClientServiceView>([], null));

        public ValueTask<Page<ClientServiceView>> ListProgramAsync(Uuid tenantId, Uuid programId,
            int limit, string? cursor, CancellationToken ct = default) =>
            ValueTask.FromResult(new Page<ClientServiceView>([], null));

        public ValueTask<Page<ClientServiceRevisionView>?> ListRevisionsAsync(Uuid tenantId,
            Uuid serviceId, int limit, string? cursor, CancellationToken ct = default) =>
            ValueTask.FromResult<Page<ClientServiceRevisionView>?>(null);

        public ValueTask<ClientServiceRevisionView?> GetRevisionAsync(Uuid tenantId,
            Uuid serviceId, long revision, CancellationToken ct = default) =>
            ValueTask.FromResult<ClientServiceRevisionView?>(null);
    }

    sealed class MissingSnapshotDirectory : ISnapshotDirectoryReader
    {
        public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
            CancellationToken ct = default) =>
            ValueTask.FromResult(default(ProjectionCheckpoint));

        public ValueTask<SnapshotView?> GetAsync(Uuid tenantId, Uuid snapshotId,
            CancellationToken ct = default) => ValueTask.FromResult<SnapshotView?>(null);

        public ValueTask<Page<SnapshotView>> ListProgramAsync(Uuid tenantId, Uuid programId,
            int limit, string? cursor, CancellationToken ct = default) =>
            ValueTask.FromResult(new Page<SnapshotView>([], null));
    }

    sealed class SourceReader(params Aggregate[] sources) : IAggregateReader
    {
        public ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate,
            CancellationToken ct = default) where TAggregate : Aggregate
        {
            var source = sources.FirstOrDefault(source => source.GetType() == aggregate.GetType() &&
                source.Stream == aggregate.Stream);
            return ValueTask.FromResult(source is not null ? (TAggregate)source : aggregate);
        }
    }
}
