using Cntryl.Fitz;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Exports.Commands;
using Badger.Features.PolicyDistribution.Events;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.PolicyDistribution.Projections;
using Badger.Features.SourceFacts.Readers;
namespace Badger.Features.PolicyDistribution.Readers;

sealed class FitzCampaignDirectory(IKvClient client)
    : FitzKvProjectionStore(client, "kv://bdgrz/policy-campaign-directory/projection-v2",
            ProjectorName),
        ICampaignDirectoryReader, ICampaignDirectoryProjection
{
    // A fresh route and checkpoint replay retained launches/closes into the new covering index.
    public const string ProjectorName = "PolicyCampaignDirectoryV2";

    public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
        CancellationToken ct = default) =>
        base.LoadCheckpointAsync(new CheckpointIdentity(ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString(), "policy-distribution-campaigns")),
            ct);

    public async ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default)
    {
        switch (domainEvent)
        {
            case PolicyCampaignLaunched launched:
                await CampaignDirectorySchema.Campaigns.InsertAsync(Transaction,
                    new CampaignSummaryView(launched.TenantId, launched.ProgramId,
                        launched.CampaignId, launched.Subject.Kind, launched.Subject.RecordId,
                        launched.Subject.Identifier, launched.Subject.Version,
                        launched.Subject.Title, launched.DueOn, "open", launched.AudienceCount,
                        launched.LaunchedAt), ct).ConfigureAwait(false);
                break;
            case PolicyCampaignClosed closed:
                var current = await CampaignDirectorySchema.Campaigns.GetAsync(Transaction,
                    closed.CampaignId, ct).ConfigureAwait(false) ??
                              throw new InvalidOperationException(
                                  "A campaign cannot close before it launched.");
                await CampaignDirectorySchema.Campaigns.ReplaceAsync(Transaction, current,
                    current with { Status = "closed" }, ct).ConfigureAwait(false);
                break;
        }
    }

    public async ValueTask<Page<CampaignSummaryView>> ListProgramAsync(Uuid tenantId,
        Uuid programId, int limit, string? cursor, CancellationToken ct = default)
    {
        await using var tx = await BeginReadAsync(tenantId.ToString(), ct).ConfigureAwait(false);
        return (await CampaignDirectorySchema.Campaigns.QueryAsync(tx,
            CampaignDirectorySchema.ByProgramLaunch.Query()
                .WithPrefix(programId.ToString()).Take(Math.Clamp(limit, 1, 200))
                .After(cursor), ct).ConfigureAwait(false)).ToPortiaPage();
    }

    public async ValueTask<IReadOnlyList<Uuid>> ListForSubjectAsync(Uuid tenantId,
        Uuid programId, Uuid subjectId, long version, CancellationToken ct = default)
    {
        var matches = new List<Uuid>();
        string? cursor = null;
        await using var tx = await BeginReadAsync(tenantId.ToString(), ct).ConfigureAwait(false);
        do
        {
            var page = await CampaignDirectorySchema.Campaigns.QueryAsync(tx,
                CampaignDirectorySchema.BySubject.Query().WithPrefix(programId.ToString(),
                    subjectId.ToString(), version.ToString("D20",
                        System.Globalization.CultureInfo.InvariantCulture))
                    .Take(200).After(cursor), ct)
                .ConfigureAwait(false);
            matches.AddRange(page.Items.Select(static campaign => campaign.CampaignId));
            cursor = page.NextCursor;
        } while (cursor is not null);
        return matches;
    }
}
