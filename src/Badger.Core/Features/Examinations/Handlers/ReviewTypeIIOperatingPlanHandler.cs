using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.Examinations.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Services;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Operations.Commands;
namespace Badger.Features.Examinations.Handlers;

public sealed class ReviewTypeIIOperatingPlanHandler(IAggregateExecutor executor,
    TimeProvider clock) : IRequestHandler<ReviewTypeIIOperatingPlan>
{
    public ValueTask<Result> HandleAsync(IRequestContext<ReviewTypeIIOperatingPlan> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (!ExaminationCommandActor.TryGet(context.Actor, context.Invocation,
                request.TenantId, out var reviewerMemberId, out var reviewerDisplay))
            return ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Type II plan review requires personal HTTP submission.")));
        if (request.Version is < 1 or > int.MaxValue)
            return ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A Type II plan review must identify a positive plan version.")));

        return executor.ExecuteAsync(new TypeIIPlan(request.TenantId, request.ProgramId,
                request.PlanId), plan => CommandFailureRequestAdapter.ToOutcome(plan.Review(
                plan.Revision, (int)request.Version, request.Outcome, request.Comments,
                reviewerMemberId, reviewerDisplay, clock.GetUtcNow())), context, ct);
    }
}
