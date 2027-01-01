using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Projections;
using Badger.Features.AccessReviews.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Versioning.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
namespace Badger.Features.AccessReviews.Models;

/// <summary>
///     One target of the completion process: the item's stream resource, which orders the targets canonically, and
///     the item id the receivers open it by. The process factory is given only this one string per step, so it carries
///     everything a receiver command needs beyond the root source fact.
/// </summary>
readonly record struct AccessReviewCompletionTarget(string Resource, Uuid ItemId)
{
    const char Separator = '|';

    public static AccessReviewCompletionTarget Of(Uuid tenantId, Uuid campaignId, Uuid itemId) =>
        new(AccessReviewEffects.ItemStreamId(tenantId, campaignId, itemId).ToString(), itemId);

    public static AccessReviewCompletionTarget Parse(string value)
    {
        var parts = value.Split(Separator);
        if (parts.Length != 2)
            throw new FormatException("A completion target has a stream resource and an item id.");
        return new AccessReviewCompletionTarget(parts[0], Uuid.Parse(parts[1], CultureInfo.InvariantCulture));
    }

    public override string ToString() => $"{Resource}{Separator}{ItemId}";
}
