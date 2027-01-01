using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
namespace Badger.Features.AccessReviews.Projections;

static class AccessReviewDirectorySchema
{
    public const string PopulationProjector = "AccessPopulationDirectoryV2";
    public const string CampaignProjector = "AccessReviewCampaignDirectoryV2";

    // Newest first through an ascending scan: a descending scan bounded by a prefix returns no
    // rows from the broker (#498), so the time component is inverted instead.
    public static readonly KvDirectoryIndex<AccessPopulationSummaryView> PopulationsByInstance = new(
        "by_instance_newest_first", 1, static population =>
            [population.SystemInstanceId.ToString(),
                (long.MaxValue - population.ObservedAt.ToUniversalTime().Ticks)
                    .ToString("D20", CultureInfo.InvariantCulture),
                population.PopulationId.ToString()]);

    public static readonly KvDirectory<AccessPopulationSummaryView, Uuid> Populations = new(
        "access_populations", ComplianceCoreJsonContext.Default.AccessPopulationSummaryView,
        static population => population.PopulationId, static id => [id.ToString()],
        [PopulationsByInstance]);

    public static readonly KvDirectoryIndex<AccessReviewCampaignSummaryView> CampaignsByLaunch = new(
        "by_launch_newest_first", 1, static campaign =>
            [(long.MaxValue - campaign.LaunchedAt.ToUniversalTime().Ticks).ToString("D20", CultureInfo.InvariantCulture),
                campaign.CampaignId.ToString()]);

    public static readonly KvDirectory<AccessReviewCampaignSummaryView, Uuid> Campaigns = new(
        "access_review_campaigns", ComplianceCoreJsonContext.Default.AccessReviewCampaignSummaryView,
        static campaign => campaign.CampaignId, static id => [id.ToString()], [CampaignsByLaunch]);

    public static EventStreamPattern PopulationPattern(Uuid tenantId) =>
        EventStreamPattern.ForPattern(tenantId.ToString(), AccessPopulation.Area);

    public static EventStreamPattern CampaignPattern(Uuid tenantId) =>
        EventStreamPattern.ForPattern(tenantId.ToString(), AccessReviewCampaign.Area);
}
