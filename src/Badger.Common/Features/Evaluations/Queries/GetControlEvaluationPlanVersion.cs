using Cntryl.Portia;
using Badger.Features.Evaluations.Models;
using Badger.Features.Operations.Contracts;
namespace Badger.Features.Evaluations.Queries;

[Discriminator("bdgrz.control.evaluation.plan.version.get", 1)]
public sealed record GetControlEvaluationPlanVersion(Uuid TenantId, Uuid ProgramId,
    Uuid ControlId, Uuid PlanVersionId)
    : IReadOnlyRequest, IRequest<ControlEvaluationPlanVersionView>, IControlOperationRequest, ICallable;
