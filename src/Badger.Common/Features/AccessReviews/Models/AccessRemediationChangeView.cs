using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.PolicyDistribution.Queries;
namespace Badger.Features.AccessReviews.Models;

/// <summary>A provider-side change reported for an item; it is not verification.</summary>
public sealed record AccessRemediationChangeView(Uuid ChangeId, string Reference,
    string Description, DateTimeOffset ChangedAt, ActorReference RecordedBy,
    DateTimeOffset RecordedAt);
