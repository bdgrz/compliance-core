using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Incidents.Models;
namespace Badger.Features.Incidents.Commands;

/// <summary>Records the record compliance incident intent required by the owning feature workflow.</summary>
[Discriminator("bdgrz.incidents.record-compliance-incident", 2)]
public sealed record RecordComplianceIncident(Uuid TenantId, Uuid ProgramId, Uuid IncidentId, ComplianceIncidentContent Content) : IRequest, IRestrictedComplianceRecordMutationRequest, ICallable, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => IncidentId;
}
