using Cntryl.Portia;
using Badger.Features.Versioning.Services;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Commands;
using Badger.Features.Workforce.Services;

namespace Badger.Features.Workforce.Handlers;

public sealed class CorrectWorkRelationshipDatesHandler(IAggregateExecutor executor, TimeProvider clock)
    : IRequestHandler<CorrectWorkRelationshipDates>
{
    public ValueTask<Result> HandleAsync(IRequestContext<CorrectWorkRelationshipDates> context, CancellationToken ct)
    {
        var request = context.Request;
        var actor = WorkforceActor.From(context);
        return executor.ExecuteAsync(new WorkRelationship(request.TenantId, request.RelationshipId),
            relationship => CommandFailureRequestAdapter.ToOutcome(relationship.CorrectDates(
                request.ExpectedRevision, request.StartDate, request.EndDate, request.Reason, actor, clock.GetUtcNow())), context, ct);
    }
}
