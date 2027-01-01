using Cntryl.Portia;
using Badger.Features.Versioning.Services;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Commands;
using Badger.Features.Workforce.Services;

namespace Badger.Features.Workforce.Handlers;

public sealed class ChangeDepartmentHandler(IAggregateExecutor executor, TimeProvider clock)
    : IRequestHandler<ChangeDepartment>
{
    public ValueTask<Result> HandleAsync(IRequestContext<ChangeDepartment> context, CancellationToken ct)
    {
        var request = context.Request;
        var actor = WorkforceActor.From(context);
        return executor.ExecuteAsync(new WorkRelationship(request.TenantId, request.RelationshipId),
            relationship => CommandFailureRequestAdapter.ToOutcome(relationship.ChangeDepartment(
                request.ExpectedRevision, request.Department, actor, clock.GetUtcNow())), context, ct);
    }
}
