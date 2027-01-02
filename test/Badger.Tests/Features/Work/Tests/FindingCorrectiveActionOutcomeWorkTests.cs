using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.Remediation.Readers;
using Badger.Features.Work.Readers;
using Badger.Features.Work.Services;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Remediation.Tests;
namespace Badger.Tests.Features.Work.Tests;

[Collection("Cassie test server")]
[Trait("Category", "CassieIntegration")]
public sealed class FindingCorrectiveActionOutcomeWorkTests
{
    [Fact]
    public async Task ShouldRefreshClosureWorkIdentityGivenFindingRecordsActionOutcome()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(ct: TestContext.Current.CancellationToken);
        var fixture = await OperationsFixture.CreateAsync();
        await using var provider = fixture.Provider;
        var (finding, source) = await FindingCorrectiveActionOutcomeWorkflowTests.TerminalAsync(fixture, "completed");
        await using var scope = provider.CreateAsyncScope();
        var events = scope.ServiceProvider.GetRequiredService<IDomainEventReader>();
        await using var directory = new CassieFindingClosureWorkItemDirectory(database.Database,
            scope.ServiceProvider.GetRequiredService<FindingReader>(), TimeProvider.System);
        var pattern = directory.SourcePattern(fixture.TenantId);
        await ProjectAsync(directory, events, pattern, ProjectionCheckpoint.Start);
        var previous = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId, ct: TestContext.Current.CancellationToken);
        var checkpoint = await directory.LoadCheckpointAsync(fixture.TenantId, TestContext.Current.CancellationToken);
        var report = FindingCorrectiveActionOutcomeWorkflowTests.Report(fixture, finding, source, "completed");

        // Act
        await RequestScenario.For(provider).GivenActor(RequestActor.System).When(report, TestContext.Current.CancellationToken).ExpectSuccess();
        var reported = await fixture.GetFindingAsync(finding.FindingId);
        var proposed = await fixture.ProposeClosureAsync(fixture.LeadUserId, reported);
        Assert.True(proposed.IsSuccess, proposed.Error?.Message);
        await ProjectAsync(directory, events, pattern, checkpoint);
        var current = await directory.LoadProgramAsync(fixture.TenantId, fixture.ProgramId, ct: TestContext.Current.CancellationToken);
        var refreshed = await fixture.GetFindingAsync(finding.FindingId);

        // Assert
        Assert.True(current.IsSuccess, current.Error?.Message);
        var candidate = Assert.Single(current.Value);
        Assert.Equal(FindingClosureWork.Candidate(refreshed)!.WorkItemId, candidate.WorkItemId);
        Assert.True(previous.IsSuccess, previous.Error?.Message);
        Assert.Empty(previous.Value);
        Assert.Equal(finding.Revision + 1, reported.Revision);
        Assert.Equal(reported.Revision + 1, refreshed.Revision);
    }

    static async Task ProjectAsync(CassieFindingClosureWorkItemDirectory directory, IDomainEventReader events,
        EventStreamPattern pattern, ProjectionCheckpoint checkpoint)
    {
        await using var batch = await directory.BeginAsync(new ProjectionBatchContext(new CheckpointIdentity(
            CassieFindingClosureWorkItemDirectory.ProjectorName, pattern), checkpoint));
        var cursor = checkpoint.Cursor;
        await foreach (var record in events.ReadAsync(pattern, cursor, CancellationToken.None))
        {
            await directory.ApplyAsync(record.Event);
            cursor = record.NextCursor;
        }
        await batch.CommitAsync(new ProjectionCheckpoint(cursor));
    }
}
