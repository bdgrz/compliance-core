using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.History;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Examinations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.AccessReviews.Readers;

/// <summary>Verifies the complete native Access owner prefix before an installed read or append.</summary>
public sealed class AccessReviewAggregateReader(IAggregateReader inner, IDomainEventReader events) : IAggregateReader
{
    public async ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate, CancellationToken ct = default)
        where TAggregate : Aggregate
    {
        ArgumentNullException.ThrowIfNull(aggregate);
        var owner = await inner.HydrateAsync(aggregate, ct).ConfigureAwait(false);
        if (owner is AccessExpectation expectation)
            _ = await AccessExpectationHistory.ReadAsync(events, expectation, ct).ConfigureAwait(false);
        else if (owner is AccessReviewCampaign campaign)
            _ = await AccessReviewCampaignHistory.ReadAsync(events, campaign, ct).ConfigureAwait(false);
        else if (owner is AccessReviewItem item)
            _ = await AccessReviewItemHistory.ReadAsync(events, item, ct).ConfigureAwait(false);
        return owner;
    }
}
