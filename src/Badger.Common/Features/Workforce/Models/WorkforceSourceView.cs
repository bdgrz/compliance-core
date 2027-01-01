using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Retention.Models;
namespace Badger.Features.Workforce.Models;

/// <summary>
///     An immutable source observation and decision. Accepted provenance binds Decision.TargetRevision;
///     only a single-record read checks whether it is still the current canonical revision.
/// </summary>
public sealed record WorkforceSourceView(Uuid TenantId, Uuid ObservationId, long Revision,
    WorkforceSourceIdentity Source, string TargetKind, Uuid TargetId, long ObservedTargetRevision,
    WorkforceSourceFacts Facts, DateTimeOffset ObservedAt, ActorReference RecordedBy,
    DateTimeOffset RecordedAt, WorkforceSourceDecision? Decision = null,
    bool RestrictedFieldsRedacted = false, long? CurrentTargetRevision = null,
    bool? AcceptedForCurrentRevision = null);
