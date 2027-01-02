using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
namespace Badger.Features.AccessReviews.Models;

/// <summary>
///     One frozen review item: a subject's effective access to an entitlement as accepted, with the
///     classification and variance known at launch. <c>SubjectUserIds</c> holds every platform member the
///     subject person was linked to, and none of them may review the item.
/// </summary>
public sealed record AccessReviewItemView(Uuid ItemId, Uuid PopulationId,
    Uuid PopulationSnapshotId, Uuid SystemInstanceId, Uuid ReviewerMemberId,
    string ProviderSubjectId, string PrincipalKind, string SubjectDisplayName,
    string Classification, Uuid? SubjectPersonId, IReadOnlyList<Uuid> SubjectUserIds,
    string ProviderEntitlementId, string EntitlementKind, string EntitlementDisplayName,
    bool Privileged, string VarianceCategory, IReadOnlyList<EffectiveAccessPathView> Paths,
    DateTimeOffset? ExpiresAt);
