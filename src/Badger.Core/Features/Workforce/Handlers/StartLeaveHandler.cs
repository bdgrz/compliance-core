using Cntryl.Portia;
using Badger.Features.Versioning.Services;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Commands;
using Badger.Features.Workforce.Services;

namespace Badger.Features.Workforce.Handlers;

public sealed class StartLeaveHandler(IAggregateExecutor executor, TimeProvider clock)
    : IRequestHandler<StartLeave>
{
    public ValueTask<Result> HandleAsync(IRequestContext<StartLeave> context, CancellationToken ct)
    {
        var request = context.Request;
        var actor = WorkforceActor.From(context);
        return executor.ExecuteAsync(new WorkRelationship(request.TenantId, request.RelationshipId),
            relationship => CommandFailureRequestAdapter.ToOutcome(relationship.StartLeave(
                request.ExpectedRevision, request.FromDate, actor, clock.GetUtcNow())), context, ct);
    }
}
