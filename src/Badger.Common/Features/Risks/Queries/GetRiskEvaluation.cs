using Cntryl.Portia;
using Badger.Features.Programs.Contracts;
using Badger.Features.Risks.Models;
namespace Badger.Features.Risks.Queries;

[Discriminator("bdgrz.risk.evaluation.get", 1)]
public sealed record GetRiskEvaluation(Uuid TenantId, Uuid ProgramId, Uuid RiskId,
    long? MinimumRevision = null)
    : IReadOnlyRequest, IRequest<RiskEvaluationView>, IProgramScopedRequest, ICallable;
