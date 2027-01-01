using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPackages.Services;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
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
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.AuditPackages.Tests;

public sealed class AuditPackageArchiveBuilderTests
{
    [Fact]
    public async Task ShouldBuildIdenticalArchiveGivenSamePinnedBytesInDifferentManifestOrder()
    {
        // Arrange
        await using var fixture = new RecordAuditPackageBuildResultHandlerTests.Fixture();
        var command = await fixture.StartBuildAsync();
        var source = await new AuditPackageSourceVerifier(fixture.Inner.Reader, fixture.Inner.ContentStore, fixture.Inner.PeriodEvents).BuildAsync(
            fixture.Inner.TenantId, fixture.PackageId, command.BuildId, 1, command.OperationId, command.Source,
            command.Intent, CancellationToken.None);
        var manifest = source.Value!.Manifest;
        var builder = new AuditPackageArchiveBuilder(fixture.Inner.ArtifactStore);

        // Act
        var first = await builder.BuildAsync(fixture.Inner.TenantId, manifest, CancellationToken.None);
        var replay = await builder.BuildAsync(fixture.Inner.TenantId,
            manifest with { Entries = manifest.Entries.Reverse().ToArray() }, CancellationToken.None);

        // Assert
        Assert.True(first.IsSuccess, first.Error?.Message);
        Assert.True(replay.IsSuccess, replay.Error?.Message);
        Assert.Equal(first.Value!.ArchiveSha256, replay.Value!.ArchiveSha256);
        Assert.Equal(first.Value.ArchiveBytes, replay.Value.ArchiveBytes);
        Assert.Equal(first.Value.ArchiveArtifactId, replay.Value.ArchiveArtifactId);
    }

    [Fact]
    public async Task ShouldKeepMissingSourcePendingGivenIdenticalDigestInAnotherTenant()
    {
        // Arrange
        await using var fixture = new RecordAuditPackageBuildResultHandlerTests.Fixture();
        var command = await fixture.StartBuildAsync();
        var source = await new AuditPackageSourceVerifier(fixture.Inner.Reader, fixture.Inner.ContentStore, fixture.Inner.PeriodEvents).BuildAsync(
            fixture.Inner.TenantId, fixture.PackageId, command.BuildId, 1, command.OperationId, command.Source,
            command.Intent, CancellationToken.None);
        var otherTenant = Uuid.CreateVersion4();

        // Act
        var result = await new AuditPackageArchiveBuilder(fixture.Inner.ArtifactStore).BuildAsync(otherTenant,
            source.Value!.Manifest with { TenantId = otherTenant }, CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.True(result.Error!.IsTransient);
    }

    [Fact]
    public async Task ShouldRefusePathTraversalGivenPinnedSourceBytes()
    {
        // Arrange
        await using var fixture = new RecordAuditPackageBuildResultHandlerTests.Fixture();
        var command = await fixture.StartBuildAsync();
        var source = await new AuditPackageSourceVerifier(fixture.Inner.Reader, fixture.Inner.ContentStore, fixture.Inner.PeriodEvents).BuildAsync(
            fixture.Inner.TenantId, fixture.PackageId, command.BuildId, 1, command.OperationId, command.Source,
            command.Intent, CancellationToken.None);
        var manifest = source.Value!.Manifest;

        // Act
        var result = await new AuditPackageArchiveBuilder(fixture.Inner.ArtifactStore).BuildAsync(fixture.Inner.TenantId,
            manifest with { Entries = [manifest.Entries[0] with { RelativePath = "../foreign.json" }] }, CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.False(result.Error!.IsTransient);
    }
}
