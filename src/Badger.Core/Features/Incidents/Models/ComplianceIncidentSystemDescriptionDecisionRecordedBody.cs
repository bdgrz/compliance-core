using Cntryl.Portia;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.Incidents.Models;

/// <summary>Transient local rule delta, never a native aggregate fact.</summary>
public sealed record ComplianceIncidentSystemDescriptionDecisionRecordedBody(Uuid TenantId, Uuid SubjectId, long Revision, Uuid? ActorMemberId, ComplianceIncidentView State, DateTimeOffset OccurredAt);
