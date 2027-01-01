using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Evaluations.Models;

public sealed record ControlEvaluationPlanVersionView(Uuid TenantId, Uuid ProgramId,
    Uuid ControlId, Uuid ControlVersionId, Uuid PlanVersionId, long Version, string Objective,
    IReadOnlyList<EvaluationProcedureStep> Steps, bool TesterIndependenceRequired,
    Uuid AuthoredByMemberId, ActorReference Author, DateTimeOffset DefinedAt);
