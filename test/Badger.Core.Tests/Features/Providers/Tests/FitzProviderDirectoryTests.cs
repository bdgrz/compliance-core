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
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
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
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Retention.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Events;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Providers.Tests;

public sealed class FitzProviderDirectoryTests
{
    static readonly ActorReference Author = NamedRecordFacts.Author;
    static readonly DateTimeOffset Now = new(2026, 10, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ShouldExhaustScopedCurrentAndRevisionPagesGivenTwoTenantsAndRetainedProviderFacts()
    {
        // Arrange
        var directory = new FitzProviderDirectory(new InMemoryKvClient());
        Uuid[] tenants = [Uuid.CreateVersion4(), Uuid.CreateVersion4()];
        Uuid[][] ids = [[Uuid.CreateVersion4(), Uuid.CreateVersion4()], [Uuid.CreateVersion4(), Uuid.CreateVersion4()]];
        foreach (var index in Enumerable.Range(0, 2))
        {
            await using var batch = await directory.BeginAsync(new ProjectionBatchContext(Identity(tenants[index]), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken);
            for (var item = 0; item < 2; item++)
            {
                await directory.ApplyAsync(Recorded(tenants[index], ids[index][item]),
                    new ProviderContent($"Provider {item}", "Supplier"), TestContext.Current.CancellationToken);
                await directory.ApplyAsync(Revised(tenants[index], ids[index][item], 2),
                    new ProviderContent($"Provider {item} revised", "Supplier"), TestContext.Current.CancellationToken);
            }
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        // Act
        var all = new List<ProviderView>();
        for (var index = 0; index < 2; index++)
        {
            string? cursor = null;
            do
            {
                var page = await directory.ListAsync(tenants[index], 1, cursor, TestContext.Current.CancellationToken);
                all.AddRange(page.Items);
                cursor = page.NextCursor;
            } while (cursor is not null);
            foreach (var id in ids[index])
            {
                var history = new List<ProviderView>();
                cursor = null;
                do
                {
                    var page = await directory.ListRevisionsAsync(tenants[index], id, 1, cursor, TestContext.Current.CancellationToken);
                    history.AddRange(page.Items);
                    cursor = page.NextCursor;
                } while (cursor is not null);
                Assert.Equal([1L, 2L], history.Select(static view => view.Revision));
                Assert.All(history, view => { Assert.Equal(tenants[index], view.TenantId); Assert.Equal(id, view.ProviderId); });
                Assert.DoesNotContain("revised", history[0].Content.Name, StringComparison.Ordinal);
                var exact = await directory.GetRevisionAsync(tenants[index], id, 1, TestContext.Current.CancellationToken);
                Assert.Equal(history[0].Content.Name, exact!.Content.Name);
                Assert.Equal(history[0].RecordedBy, exact.RecordedBy);
                Assert.Equal(history[0].RecordedAt, exact.RecordedAt);
            }
        }
        var first = await directory.ListAsync(tenants[0], 1, null, TestContext.Current.CancellationToken);
        var revisions = await directory.ListRevisionsAsync(tenants[0], ids[0][0], 1, null, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(ids.SelectMany(static ids => ids).Order(), all.Select(static view => view.ProviderId).Order());
        Assert.All(all, view => { Assert.Equal(2, view.Revision); Assert.EndsWith("revised", view.Content.Name, StringComparison.Ordinal); Assert.Equal("manual", view.SourceKind); });
        Assert.Null(await directory.GetAsync(tenants[1], ids[0][0], TestContext.Current.CancellationToken));
        Assert.Null(await directory.GetRevisionAsync(tenants[1], ids[0][0], 1, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<KvDirectoryQueryException>(async () => await directory.ListAsync(tenants[1], 1, first.NextCursor, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<KvDirectoryQueryException>(async () => await directory.ListRevisionsAsync(tenants[0], ids[0][0], 1, first.NextCursor, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<KvDirectoryQueryException>(async () => await directory.ListRevisionsAsync(tenants[0], ids[0][1], 1, revisions.NextCursor, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldRetainHistoryAndRejectChangedReplayGivenCommittedProviderRevisions()
    {
        // Arrange
        var directory = new FitzProviderDirectory(new InMemoryKvClient());
        var tenantId = Uuid.CreateVersion4();
        var id = Uuid.CreateVersion4();
        var first = Recorded(tenantId, id);
        var second = Revised(tenantId, id, 2);
        await using (var initial = await directory.BeginAsync(new ProjectionBatchContext(Identity(tenantId), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(first, new ProviderContent("Original", "Supplier"), TestContext.Current.CancellationToken);
            await directory.ApplyAsync(second, new ProviderContent("Revised", "Supplier"), TestContext.Current.CancellationToken);
            await initial.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        // Act
        await using (var replay = await directory.BeginAsync(new ProjectionBatchContext(Identity(tenantId), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(first, new ProviderContent("Original", "Supplier"), TestContext.Current.CancellationToken);
            await directory.ApplyAsync(second, new ProviderContent("Revised", "Supplier"), TestContext.Current.CancellationToken);
            await replay.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }
        await using (var changed = await directory.BeginAsync(new ProjectionBatchContext(Identity(tenantId), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
            await Assert.ThrowsAsync<InvalidOperationException>(async () => await directory.ApplyAsync(
                first, new ProviderContent("Replacement", "Supplier"), TestContext.Current.CancellationToken));

        // Assert
        Assert.Equal("Original", (await directory.GetRevisionAsync(tenantId, id, 1, TestContext.Current.CancellationToken))!.Content.Name);
        Assert.Equal("Revised", (await directory.GetAsync(tenantId, id, TestContext.Current.CancellationToken))!.Content.Name);
        Assert.Equal(2, (await directory.ListRevisionsAsync(tenantId, id, 10, null, TestContext.Current.CancellationToken)).Items.Length);
    }

    [Theory]
    [InlineData("foreign_tenant")]
    [InlineData("empty_tenant")]
    [InlineData("empty_provider")]
    public async Task ShouldRejectBeforeCommitGivenEventOutsideItsTenantBatch(string invalid)
    {
        // Arrange
        var directory = new FitzProviderDirectory(new InMemoryKvClient());
        var tenantId = Uuid.CreateVersion4();
        var ev = Recorded(invalid == "foreign_tenant" ? Uuid.CreateVersion4() :
            invalid == "empty_tenant" ? Uuid.Empty : tenantId,
            invalid == "empty_provider" ? Uuid.Empty : Uuid.CreateVersion4());

        // Act
        await using var batch = await ((IProviderProjection)directory).BeginAsync(
            new ProjectionBatchContext(Identity(tenantId), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken);

        // Assert
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await directory.ApplyAsync(ev, new ProviderContent("Provider", "Supplier"), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldRecoverWithoutPartialRowsGivenAbortedProjectionBatch()
    {
        // Arrange
        var directory = new FitzProviderDirectory(new InMemoryKvClient());
        var tenantId = Uuid.CreateVersion4();
        var id = Uuid.CreateVersion4();
        var first = Recorded(tenantId, id);
        var second = Revised(tenantId, id, 2);

        // Act
        await using (var interrupted = await directory.BeginAsync(new ProjectionBatchContext(Identity(tenantId), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(first, new ProviderContent("Provider", "Supplier"), TestContext.Current.CancellationToken);
            await Assert.ThrowsAsync<InvalidOperationException>(async () => await directory.ApplyAsync(
                second with { Revision = 3 }, new ProviderContent("Revised", "Supplier"), TestContext.Current.CancellationToken));
        }
        var before = await directory.GetAsync(tenantId, id, TestContext.Current.CancellationToken);
        await using (var retry = await directory.BeginAsync(new ProjectionBatchContext(Identity(tenantId), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(first, new ProviderContent("Provider", "Supplier"), TestContext.Current.CancellationToken);
            await directory.ApplyAsync(second, new ProviderContent("Revised", "Supplier"), TestContext.Current.CancellationToken);
            await retry.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        // Assert
        Assert.Null(before);
        Assert.Equal(2, (await directory.GetAsync(tenantId, id, TestContext.Current.CancellationToken))!.Revision);
        Assert.Equal(2, (await directory.ListRevisionsAsync(tenantId, id, 10, null, TestContext.Current.CancellationToken)).Items.Length);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task ShouldRejectRevisionGivenNoRecordedPredecessor(long revision)
    {
        // Arrange
        var directory = new FitzProviderDirectory(new InMemoryKvClient());
        var tenantId = Uuid.CreateVersion4();
        var ev = Revised(tenantId, Uuid.CreateVersion4(), revision);

        // Act
        await using var batch = await directory.BeginAsync(new ProjectionBatchContext(Identity(tenantId), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken);

        // Assert
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await directory.ApplyAsync(ev, new ProviderContent("Unrecorded", "Supplier"), TestContext.Current.CancellationToken));
    }

    static ProviderRecorded Recorded(Uuid tenantId, Uuid providerId) =>
        NamedRecordFacts.ProviderRecordedFact(tenantId, providerId, Author, Now);

    static ProviderRevised Revised(Uuid tenantId, Uuid providerId, long revision) =>
        NamedRecordFacts.ProviderRevisedFact(tenantId, providerId, revision, Author, Now.AddMinutes(1));

    static CheckpointIdentity Identity(Uuid tenantId) => new(FitzProviderDirectory.ProjectorName,
        EventStreamPattern.ForPattern(tenantId.ToString(), Provider.Area));
}
