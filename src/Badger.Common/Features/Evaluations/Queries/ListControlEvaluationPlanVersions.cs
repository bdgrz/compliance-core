using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Evaluations.Models;
using Badger.Features.Operations.Contracts;
namespace Badger.Features.Evaluations.Queries;

[Discriminator("bdgrz.control.evaluation.plan.versions.list", 1)]
public sealed record ListControlEvaluationPlanVersions(Uuid TenantId, Uuid ProgramId,
    Uuid ControlId, int Limit = 50, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<ControlEvaluationPlanVersionView>>, IControlOperationRequest, ICallable;
