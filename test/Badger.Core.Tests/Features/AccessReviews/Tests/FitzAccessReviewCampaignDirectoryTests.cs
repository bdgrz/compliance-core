using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Badger.Features.AccessReviews.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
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
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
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
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Events;
using Badger.Features.AccessReviews.Models;
using Badger.Features.AccessReviews.Projections;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.AccessReviews.Tests;

public sealed class FitzAccessReviewCampaignDirectoryTests
{
    static readonly int[] LaunchOffsets = [0, 2, 1];
    [Fact]
    public async Task ShouldPageNewestCompletedCampaignsGivenPrefixCompatibleBrokerTraversal()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var content = AccessReviewCampaignFacts.NewStore();
        var directory = new FitzAccessReviewCampaignDirectory(new PrefixCompatibleKvClient(new InMemoryKvClient()),
            content);
        var now = new DateTimeOffset(2026, 10, 2, 0, 0, 0, TimeSpan.Zero);
        var actor = ActorReference.ForMember(Uuid.CreateVersion4(), "Reviewer");
        var launched = new List<AccessReviewCampaignLaunched>();
        foreach (var offset in LaunchOffsets)
            launched.Add(await AccessReviewCampaignFacts.LaunchedAsync(content, tenantId, Uuid.CreateVersion4(),
                $"Campaign {offset}", now.AddDays(30), Uuid.CreateVersion4(), new string('a', 64), [], [], actor,
                now.AddMinutes(offset)));
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(
            new CheckpointIdentity(AccessReviewDirectorySchema.CampaignProjector,
                AccessReviewDirectorySchema.CampaignPattern(tenantId)), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            foreach (var campaign in launched)
                await directory.ApplyAsync(campaign, TestContext.Current.CancellationToken);
            await directory.ApplyAsync(await AccessReviewCampaignFacts.CompletedAsync(content, tenantId,
                launched[1].CampaignId, 2, new AccessReviewCampaignCompletionView(Uuid.CreateVersion4(),
                    new string('b', 64), "Complete", actor, now.AddDays(1)), actor), TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        // Act
        var first = await directory.ListAsync(tenantId, 2, null, TestContext.Current.CancellationToken);
        var second = await directory.ListAsync(tenantId, 2, first.NextCursor, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(new[] { launched[1].CampaignId, launched[2].CampaignId },
            first.Items.Select(static row => row.CampaignId));
        Assert.Equal(AccessReviewCampaign.Completed, first.Items[0].Status);
        Assert.NotNull(first.Items[0].FinalSnapshotId);
        Assert.Equal(launched[0].CampaignId, Assert.Single(second.Items).CampaignId);
        Assert.Null(second.NextCursor);
        Assert.Empty((await directory.ListAsync(Uuid.CreateVersion4(), 2, null, TestContext.Current.CancellationToken)).Items);
    }

    sealed class PrefixCompatibleKvClient(IKvClient inner) : IKvClient
    {

        public async Task<IKvTransaction> BeginAsync(string route,
            KvMode mode = KvMode.ReadWrite, CancellationToken ct = default) =>
            new PrefixCompatibleTransaction(await inner.BeginAsync(route, mode, ct));

        public Task<KvSubscription> SubscribeAsync(string pattern, CancellationToken ct = default) =>
            inner.SubscribeAsync(pattern, ct);

        sealed class PrefixCompatibleTransaction(IKvTransaction inner) : IKvTransaction
        {
            public string Route => inner.Route;
            public Task<KvGetResult> GetAsync(ReadOnlyMemory<byte> key, CancellationToken ct = default) =>
                inner.GetAsync(key, ct);
            public Task PutAsync(ReadOnlyMemory<byte> key, ReadOnlyMemory<byte> value,
                CancellationToken ct = default) => inner.PutAsync(key, value, ct);
            public Task InsertAsync(ReadOnlyMemory<byte> key, ReadOnlyMemory<byte> value,
                CancellationToken ct = default) => inner.InsertAsync(key, value, ct);
            public Task DeleteAsync(ReadOnlyMemory<byte> key, CancellationToken ct = default) =>
                inner.DeleteAsync(key, ct);
            public Task DeleteRangeAsync(ReadOnlyMemory<byte> startKey, ReadOnlyMemory<byte> endKey,
                CancellationToken ct = default) => inner.DeleteRangeAsync(startKey, endKey, ct);
            public async Task<KvScanResult> ScanAsync(KvScanQuery query, CancellationToken ct = default)
            {
                // Reproduce the deployed broker's empty reverse prefix-range traversal (#498).
                if (query.Reverse && query.StartKey is not null && query.EndKey is not null)
                    return new KvScanResult([], false);
                var result = await inner.ScanAsync(query, ct);

                return result;
            }
            public Task CommitAsync(KvDurability durability, CancellationToken ct = default) =>
                inner.CommitAsync(durability, ct);
            public Task RollbackAsync(CancellationToken ct = default) => inner.RollbackAsync(ct);
            public ValueTask DisposeAsync() => inner.DisposeAsync();
        }
    }
}
