using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Artifacts.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.AuditPopulations.Tests;

public sealed partial class GenerateAuditPopulationExportHandlerTests
{
    [Fact]
    public async Task ShouldKeepOriginalArtifactPresentationGivenAuditPopulationExportProcessNativeBoundary()
    {
        // Arrange: real CSV construction, governed artifact registration and retention, with a declared test inspector.
        await using var fixture = new Fixture(ArtifactInspectionState.NotInspected);
        var population = await fixture.SeedPopulationAsync(frozen: true);
        var request = fixture.Request(population, "csv", "original-export-receipt");
        var context = fixture.Context(request);
        var first = await fixture.Handler().HandleAsync(context, CancellationToken.None);
        Assert.True(first.IsSuccess, first.Error?.Message);
        Assert.Equal(EvidenceArtifactStates.PendingInspection, first.Value.ArtifactState);
        var artifact = await fixture.ArtifactAsync(first.Value.Export.ArtifactId);
        Assert.Null(artifact.RecordInspection(EvidenceInspectionOutcome.Clean, Now.AddHours(2)));
        await fixture.Writer.SaveAsync(artifact, new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);

        // Act
        var retry = await fixture.Handler().HandleAsync(context, CancellationToken.None);
        var current = await fixture.ArtifactAsync(first.Value.Export.ArtifactId);

        // Assert
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.Equal(EvidenceArtifactStates.Available, current.State);
        Assert.Equal(first.Value.Export, retry.Value.Export);
        Assert.Equal(EvidenceArtifactStates.Available, retry.Value.ArtifactState);
        Assert.Equal(1, fixture.Inspector.Calls);
    }

    [Fact]
    public async Task ShouldKeepFrozenPopulationContentIndependentGivenAuditPopulationExportProcessNativeBoundary()
    {
        // Arrange
        await using var fixture = new Fixture(ArtifactInspectionState.Clean);
        var population = await fixture.SeedPopulationAsync(frozen: true);
        var before = await fixture.PopulationAsync(population);

        // Act
        var result = await fixture.Handler().HandleAsync(fixture.Context(fixture.Request(population, "csv", "independent-export")),
            CancellationToken.None);
        var after = await fixture.PopulationAsync(population);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(before.Current!.Current!.Version, after.Current!.Current!.Version);
        Assert.Equal(before.Current!.Current!.ContentSha256, after.Current!.Current!.ContentSha256);
    }
}
