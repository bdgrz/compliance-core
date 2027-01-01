using Cntryl.Portia;
using Badger.Features.Versioning.Services;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Commands;
using Badger.Features.Workforce.Services;

namespace Badger.Features.Workforce.Handlers;

public sealed class StartWorkRelationshipHandler(IAggregateExecutor executor, TimeProvider clock)
    : IRequestHandler<StartWorkRelationship>
{
    public ValueTask<Result> HandleAsync(IRequestContext<StartWorkRelationship> context, CancellationToken ct)
    {
        var request = context.Request;
        var actor = WorkforceActor.From(context);
        return executor.ExecuteAsync(new WorkRelationship(request.TenantId, request.RelationshipId),
            relationship => CommandFailureRequestAdapter.ToOutcome(relationship.Start(
                request.ExpectedRevision, request.StartDate, actor, clock.GetUtcNow())), context, ct);
    }
}
