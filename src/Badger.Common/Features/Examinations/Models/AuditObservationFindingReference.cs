using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Examinations.Models;

/// <summary>An exact finding revision read from its authoritative owner before linking.</summary>
public sealed record AuditObservationFindingReference(Uuid TenantId, Uuid ProgramId,
    Uuid FindingId, long Revision, FindingSource Source);
