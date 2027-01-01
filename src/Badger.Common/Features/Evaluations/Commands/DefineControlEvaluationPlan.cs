using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Evaluations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Evaluations.Commands;

[Discriminator("bdgrz.control.evaluation.plan.define", 1)]
public sealed record DefineControlEvaluationPlan(Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    Uuid ControlVersionId, long ExpectedVersion, string Objective,
    IReadOnlyList<EvaluationProcedureStep>? Steps,
    bool TesterIndependenceRequired)
    : IRequest<PortiaCreateOutcome<ControlEvaluationPlanVersionView>>, IProgramScopedRequest, IClientManagementMutationRequest, ICallable, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => ControlEvaluationPlanIdentity.For(TenantId, ProgramId, ControlId, ExpectedVersion);
}
