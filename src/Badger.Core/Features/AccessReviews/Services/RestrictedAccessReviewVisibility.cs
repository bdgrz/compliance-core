using Cntryl.Portia;
using Badger.Features.AccessReviews.Projections;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessReviews.Services;

static class RestrictedAccessReviewVisibility
{
    public static async ValueTask<bool> CanReadPopulationAsync(IAggregateReader reader,
        RestrictedApplicationVisibility visibility, Uuid tenantId, Uuid userId,
        Uuid populationId, CancellationToken ct)
    {
        var population = await reader.HydrateAsync(new AccessPopulation(tenantId, populationId), ct)
            .ConfigureAwait(false);
        return population.Opened is { } opened &&
               await visibility.CanReadSystemInstanceAsync(tenantId, userId,
                   opened.ApplicationId, opened.SystemInstanceId, ct).ConfigureAwait(false);
    }

    public static async ValueTask<bool> CanReadCampaignItemsAsync(
        RestrictedApplicationVisibility visibility, Uuid tenantId, Uuid userId,
        AccessReviewCampaignSnapshot campaign, IReadOnlyCollection<Uuid>? itemIds = null,
        CancellationToken ct = default)
    {
        if (campaign.Launched is not { } launched)
            return false;

        var items = launched.Items.AsEnumerable();
        if (itemIds is not null)
        {
            var selected = new List<AccessReviewItemView>(itemIds.Count);
            foreach (var itemId in itemIds.Distinct())
            {
                var item = launched.Items.FirstOrDefault(candidate => candidate.ItemId == itemId);
                if (item is null)
                    return false;
                selected.Add(item);
            }
            items = selected;
        }

        foreach (var systemInstanceId in items.Select(static item => item.SystemInstanceId)
                     .Distinct())
        {
            if (!await visibility.CanReadSystemInstanceAsync(tenantId, userId,
                    systemInstanceId, ct).ConfigureAwait(false))
                return false;
        }
        return true;
    }
}
