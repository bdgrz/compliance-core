using Badger.Features.Workforce.Projections;
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Versioning.Models;
using Badger.Features.Workforce.Readers;
using Badger.Features.Workforce.Services;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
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
using Badger.Features.AccessControl.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Events;
using Badger.Features.Workforce.Models;
using Badger.Tests;
namespace Badger.Tests.Features.Workforce.Tests;

[Collection("Cassie test server")]
[Trait("Category", "CassieIntegration")]
public sealed class WorkforceObservationResolutionTests
{
    static readonly DateTimeOffset Now = new(2026, 9, 30, 12, 0, 0, TimeSpan.Zero);
    static readonly ActorReference Author = ActorReference.ForMember(Uuid.CreateVersion4(), "Author");

    [Fact]
    public void ShouldResolveWithAttributionAndReplayGivenOpenObservation()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var resolution = new WorkforceObservationResolution(tenantId, Uuid.CreateVersion4());

        // Act
        var resolved = resolution.Resolve("resolved", " Access removed in IdP ", Author, Now);
        var replay = resolution.Resolve("resolved", "Access removed in IdP", Author, Now);
        var changed = resolution.Resolve("dismissed", "Not applicable", Author, Now);

        // Assert
        Assert.Null(resolved);
        Assert.Null(replay);
        Assert.Equal(CommandFailureCode.StateConflict, Assert.IsType<CommandFailure>(changed).Code);
        var ev = Assert.IsType<WorkforceObservationResolved>(Assert.Single(
            new AggregateScenario<WorkforceObservationResolution>(resolution).PendingEvents));
        Assert.Equal("Access removed in IdP", ev.Note);
        Assert.Equal(Author, ev.Actor);
        Assert.Equal(resolution.Id, ev.ObservationId);
    }

    [Theory]
    [InlineData("reopened", "note")]
    [InlineData("resolved", " ")]
    public void ShouldRejectResolutionGivenInvalidOutcomeOrNote(string outcome, string note)
    {
        // Arrange
        var resolution = new WorkforceObservationResolution(Uuid.CreateVersion4(),
            Uuid.CreateVersion4());

        // Act
        var result = resolution.Resolve(outcome, note, Author, Now);

        // Assert
        Assert.Equal(CommandFailureCode.InvalidContent, Assert.IsType<CommandFailure>(result).Code);
    }

    [Fact]
    public async Task ShouldProjectResolutionsPerTenantGivenResolvedObservations()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieWorkforceSchema.Statements, ct: TestContext.Current.CancellationToken);
        await using var directory = new CassieWorkforceObservationResolutionDirectory(database.Database);
        var tenantId = Uuid.CreateVersion4();
        var observationId = Uuid.CreateVersion4();
        var open = Uuid.CreateVersion4();
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(
                         new CheckpointIdentity("WorkforceObservationResolutionsV1",
                             EventStreamPattern.ForPattern(tenantId.ToString(),
                                 "workforce-observation-resolutions")),
                         ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(new WorkforceObservationResolved(tenantId, observationId,
                "dismissed", "Contractor tracked outside HR", Author, Now), TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        // Act
        var found = await directory.GetManyAsync(tenantId, [observationId, open], TestContext.Current.CancellationToken);
        var alien = await directory.GetManyAsync(Uuid.CreateVersion4(), [observationId], TestContext.Current.CancellationToken);

        // Assert
        var resolution = Assert.Single(found).Value;
        Assert.Equal("dismissed", resolution.Resolution);
        Assert.Equal(Author, resolution.ResolvedBy);
        Assert.Empty(alien);
    }

    [Fact]
    public void ShouldOverlayStatusGivenResolution()
    {
        // Arrange
        var resolution = new WorkforceObservationResolutionView(Uuid.CreateVersion4(),
            Uuid.CreateVersion4(), "dismissed", "Accepted", Author, Now);

        // Act
        var open = WorkforceObservationStatus.Of(null);
        var dismissed = WorkforceObservationStatus.Of(resolution);

        // Assert
        Assert.Equal("open", open);
        Assert.Equal("dismissed", dismissed);
    }
}
