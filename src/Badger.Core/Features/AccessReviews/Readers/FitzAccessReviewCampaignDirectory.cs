using Cntryl.Fitz;
using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessReviews.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Events;
using Badger.Features.AccessReviews.Models;
using Badger.Features.AccessReviews.Projections;
using Badger.Features.Exports.Commands;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.AccessReviews.Readers;

/// <summary>Projects campaign identities and status; replays are idempotent.</summary>
sealed class FitzAccessReviewCampaignDirectory(IKvClient client, IImmutableContentStore content)
    : FitzKvProjectionStore(client, "kv://bdgrz/access-review-campaign-directory-v2/projection",
            AccessReviewDirectorySchema.CampaignProjector),
        IAccessReviewCampaignDirectoryReader, IAccessReviewCampaignDirectoryProjection
{
    public async ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default)
    {
        var directory = AccessReviewDirectorySchema.Campaigns;
        switch (domainEvent)
        {
            case AccessReviewCampaignLaunched launched:
                if (await directory.GetAsync(Transaction, launched.CampaignId, ct).ConfigureAwait(false) is null)
                {
                    var items = await AccessReviewContent.ReadAsync<IReadOnlyList<AccessReviewItemView>>(content,
                        launched.TenantId, launched.ItemsManifest, ct).ConfigureAwait(false);
                    await directory.InsertAsync(Transaction, new AccessReviewCampaignSummaryView(
                        launched.TenantId, launched.CampaignId, launched.Name, launched.Deadline,
                        AccessReviewCampaign.Active, items.Count, launched.SnapshotId,
                        launched.LaunchedAt, null, null), ct).ConfigureAwait(false);
                }
                break;
            case AccessReviewCampaignCompleted completed:
                {
                    var existing = await directory.GetAsync(Transaction, completed.CampaignId, ct)
                        .ConfigureAwait(false) ?? throw new InvalidOperationException(
                        "A completion cannot project before the campaign was launched.");
                    if (existing.Status != AccessReviewCampaign.Completed)
                    {
                        var completion = await AccessReviewContent.ReadAsync<AccessReviewCampaignCompletionView>(
                            content, completed.TenantId, completed.CompletionContent, ct).ConfigureAwait(false);
                        await directory.ReplaceAsync(Transaction, existing, existing with
                        {
                            Status = AccessReviewCampaign.Completed,
                            FinalSnapshotId = completion.SnapshotId,
                            CompletedAt = completion.CompletedAt,
                        }, ct).ConfigureAwait(false);
                    }
                    break;
                }
        }
    }

    public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
        CancellationToken ct = default) =>
        base.LoadCheckpointAsync(new CheckpointIdentity(AccessReviewDirectorySchema.CampaignProjector,
            AccessReviewDirectorySchema.CampaignPattern(tenantId)), ct);

    public async ValueTask<Page<AccessReviewCampaignSummaryView>> ListAsync(Uuid tenantId,
        int limit, string? cursor, CancellationToken ct = default)
    {
        await using var tx = await BeginReadAsync(tenantId.ToString(), ct).ConfigureAwait(false);
        return (await AccessReviewDirectorySchema.Campaigns.QueryAsync(tx,
            AccessReviewDirectorySchema.CampaignsByLaunch.Query()
                .Take(Math.Clamp(limit, 1, 200)).After(cursor), ct).ConfigureAwait(false)).ToPortiaPage();
    }
}
