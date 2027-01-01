using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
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
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Readers;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SourceUse.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.TechnologyInventory.Models;
namespace Badger.Tests.Features.TechnologyInventory.Tests;

public sealed class FitzInventoryRegisterDirectoryTests
{
    static readonly ActorReference Author = ActorReference.ForMember(Uuid.CreateVersion4(), "Recorder");
    static readonly Uuid Owner = Uuid.CreateVersion4();
    static readonly DateTimeOffset Now = new(2026, 10, 2, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ShouldExhaustScopedPagesAndHistoryGivenTwoTenantsOfLocationsAndProcesses()
    {
        // Arrange
        var directory = new FitzInventoryRegisterDirectory(new InMemoryKvClient());
        Uuid[] tenants = [Uuid.CreateVersion4(), Uuid.CreateVersion4()];
        Uuid[][] locations = [[Uuid.CreateVersion4(), Uuid.CreateVersion4()], [Uuid.CreateVersion4(), Uuid.CreateVersion4()]];
        Uuid[][] processes = [[Uuid.CreateVersion4(), Uuid.CreateVersion4()], [Uuid.CreateVersion4(), Uuid.CreateVersion4()]];
        foreach (var t in new[] { 0, 1 })
        {
            await using var batch = await directory.BeginAsync(new ProjectionBatchContext(Identity(tenants[t]), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken);
            for (var i = 0; i < 2; i++)
            {
                await directory.ApplyAsync(NamedRecordFacts.LocationFact(tenants[t], locations[t][i], 1, Author, Now),
                    Loc($"Site {i}"), TestContext.Current.CancellationToken);
                await directory.ApplyAsync(NamedRecordFacts.LocationFact(tenants[t], locations[t][i], 2, Author,
                    Now.AddMinutes(1)), Loc($"Site {i} renamed"), TestContext.Current.CancellationToken);
                await directory.ApplyAsync(NamedRecordFacts.ProcessFact(tenants[t], processes[t][i], 1, Author, Now),
                    Proc($"Process {i}"), TestContext.Current.CancellationToken);
            }
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        // Act
        var seenLocations = new List<LocationView>();
        var seenProcesses = new List<OperationalProcessView>();
        string? cursor = null;
        do
        {
            var page = await directory.ListLocationsAsync(tenants[0], 1, cursor, TestContext.Current.CancellationToken);
            seenLocations.AddRange(page.Items);
            cursor = page.NextCursor;
        } while (cursor is not null);
        do
        {
            var page = await directory.ListOperationalProcessesAsync(tenants[0], 1, cursor, TestContext.Current.CancellationToken);
            seenProcesses.AddRange(page.Items);
            cursor = page.NextCursor;
        } while (cursor is not null);
        var history = await directory.ListLocationRevisionsAsync(tenants[0], locations[0][0], 10, null, TestContext.Current.CancellationToken);
        var firstPage = await directory.ListLocationsAsync(tenants[0], 1, null, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(locations[0].Order(), seenLocations.Select(static view => view.LocationId).Order());
        Assert.All(seenLocations, view => { Assert.Equal(tenants[0], view.TenantId); Assert.Equal(2, view.Revision); });
        Assert.Equal(processes[0].Order(), seenProcesses.Select(static view => view.OperationalProcessId).Order());
        Assert.All(seenProcesses, view => Assert.Equal(tenants[0], view.TenantId));
        Assert.Equal([1L, 2L], history.Items.Select(static view => view.Revision));
        Assert.Equal("manual", history.Items[0].SourceKind);
        Assert.Null(await directory.GetLocationAsync(tenants[1], locations[0][0], TestContext.Current.CancellationToken));
        Assert.Null(await directory.GetOperationalProcessAsync(tenants[1], processes[0][0], TestContext.Current.CancellationToken));
        Assert.Empty((await directory.ListLocationRevisionsAsync(tenants[1], locations[0][0], 10, null, TestContext.Current.CancellationToken)).Items);
        await Assert.ThrowsAsync<KvDirectoryQueryException>(async () =>
            await directory.ListLocationsAsync(tenants[1], 1, firstPage.NextCursor, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldRetainHistoryAndRejectChangedReplayGivenCommittedRevisions()
    {
        // Arrange
        var directory = new FitzInventoryRegisterDirectory(new InMemoryKvClient());
        var tenantId = Uuid.CreateVersion4();
        var id = Uuid.CreateVersion4();
        var first = NamedRecordFacts.LocationFact(tenantId, id, 1, Author, Now);
        var second = NamedRecordFacts.LocationFact(tenantId, id, 2, Author, Now.AddMinutes(1));
        await using (var initial = await directory.BeginAsync(new ProjectionBatchContext(Identity(tenantId), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(first, Loc("Original"), TestContext.Current.CancellationToken);
            await directory.ApplyAsync(second, Loc("Revised"), TestContext.Current.CancellationToken);
            await initial.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        // Act
        await using (var replay = await directory.BeginAsync(new ProjectionBatchContext(Identity(tenantId), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(first, Loc("Original"), TestContext.Current.CancellationToken);
            await directory.ApplyAsync(second, Loc("Revised"), TestContext.Current.CancellationToken);
            await replay.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }
        await using (var changed = await directory.BeginAsync(new ProjectionBatchContext(Identity(tenantId), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
            await Assert.ThrowsAsync<InvalidOperationException>(async () => await directory.ApplyAsync(
                first, Loc("Replacement"), TestContext.Current.CancellationToken));

        // Assert
        Assert.Equal("Revised", (await directory.GetLocationAsync(tenantId, id, TestContext.Current.CancellationToken))!.Content.Name);
        Assert.Equal(2, (await directory.ListLocationRevisionsAsync(tenantId, id, 10, null, TestContext.Current.CancellationToken)).Items.Length);
    }

    [Fact]
    public async Task ShouldRejectBeforeCommitGivenRevisionWithoutPredecessor()
    {
        // Arrange
        var directory = new FitzInventoryRegisterDirectory(new InMemoryKvClient());
        var tenantId = Uuid.CreateVersion4();
        await using var batch = await directory.BeginAsync(new ProjectionBatchContext(Identity(tenantId), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken);

        // Act
        var gap = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await directory.ApplyAsync(NamedRecordFacts.ProcessFact(tenantId, Uuid.CreateVersion4(), 2, Author, Now),
                Proc("Orphan"), TestContext.Current.CancellationToken));

        // Assert
        Assert.Contains("predecessor", gap.Message, StringComparison.Ordinal);
    }

    static LocationContent Loc(string name) => new("physical_site", name, null, Owner, "active");

    static OperationalProcessContent Proc(string name) =>
        new(name, "Purpose", Owner, null, null, "active");

    static CheckpointIdentity Identity(Uuid tenantId) => new(FitzInventoryRegisterDirectory.ProjectorName,
        EventStreamPattern.ForPattern(tenantId.ToString(), "inventory-registers"));
}
