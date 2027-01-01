using Cntryl.Portia;
using Badger.Features.Evaluations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Evaluations.Queries;

[Discriminator("bdgrz.control.evaluation.get", 1)]
public sealed record GetControlEvaluation(Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    Uuid EvaluationId)
    : IReadOnlyRequest, IRequest<ControlEvaluationView>, IProgramReadRequest, ICallable;
