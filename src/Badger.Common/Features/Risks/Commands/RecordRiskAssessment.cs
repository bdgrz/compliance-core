using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;
using Badger.Features.Risks.Models;
namespace Badger.Features.Risks.Commands;

[Discriminator("bdgrz.risk.assessment.record", 1)]
public sealed record RecordRiskAssessment(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid RiskId,
    long ExpectedRevision, long MethodVersion, string Phase, int Likelihood, int Impact,
    string Rationale) : IRequest<RiskAssessmentView>, IProgramScopedRequest, IClientManagementMutationRequest, ICallable, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
