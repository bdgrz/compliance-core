using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Risks.Commands;

/// <summary>
///     Requests a residual assessment. It relies on the current risk method, the risk's reassessment triggers and,
///     under mitigate, an accepted control treatment, so it is acknowledged with 202 and recorded only once the owners
///     of those facts hold them. The risk evaluation reports whether the decision is pending, recorded or refused.
/// </summary>
[Discriminator("bdgrz.risk.residual-assessment.record", 1)]
public sealed record RecordResidualRiskAssessment(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid RiskId,
    long ExpectedRevision, long MethodVersion, int Likelihood, int Impact, string Rationale)
    : IRequest<OperationAcceptedResponse>, IProgramScopedRequest, IClientManagementMutationRequest, ICallable, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
