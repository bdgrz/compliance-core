using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Incidents.Models;
namespace Badger.Features.Incidents.Commands;

/// <summary>
///     Assesses the current incident version. <paramref name="CommandId" /> is the logical identity of the
///     operation; an exact retry replays the original acceptance and appends nothing.
/// </summary>
[Discriminator("bdgrz.incidents.assess-compliance-incident", 2)]
public sealed record AssessComplianceIncident(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid IncidentId, long ExpectedRevision, ComplianceIncidentImpactAssessmentContent Content)
    : IRequest, IRestrictedComplianceRecordMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
