using Badger.Features.Versioning.Services;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Commands;
using Badger.Features.Workforce.Services;
using Cntryl.Portia;

namespace Badger.Features.Workforce.Handlers;

public sealed class RetireServiceIdentityHandler(IAggregateExecutor executor, TimeProvider clock) : IRequestHandler<RetireServiceIdentity>
{
    public ValueTask<Result> HandleAsync(IRequestContext<RetireServiceIdentity> context, CancellationToken ct)
    {
        var request = context.Request;
        var actor = WorkforceActor.From(context);
        var now = clock.GetUtcNow();
        return executor.ExecuteAsync(new ServiceIdentity(request.TenantId, request.ServiceIdentityId),
            identity => CommandFailureRequestAdapter.ToOutcome(identity.Retire(request.ExpectedRevision, request.Reason, actor, now)), context, ct);
    }
}
