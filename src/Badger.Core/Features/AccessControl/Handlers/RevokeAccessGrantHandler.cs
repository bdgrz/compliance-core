using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
namespace Badger.Features.AccessControl.Handlers;

public sealed class RevokeAccessGrantHandler(IAggregateExecutor executor, TimeProvider clock)
    : IRequestHandler<RevokeAccessGrant>
{
    public ValueTask<Result> HandleAsync(IRequestContext<RevokeAccessGrant> context, CancellationToken ct)
    {
        var request = context.Request;
        return executor.ExecuteAsync(new AccessGrant(request.TenantId, request.GrantId),
            grant => AggregateOutcome.CommitOnSuccess(grant.Revoke(
                AccessGrantActor.From(context, request.TenantId), clock.GetUtcNow())), context, ct);
    }
}
