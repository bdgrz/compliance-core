using Badger.Features.Versioning.Services;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Commands;
using Badger.Features.Workforce.Services;
using Cntryl.Portia;

namespace Badger.Features.Workforce.Handlers;

public sealed class DisableServiceIdentityHandler(IAggregateExecutor executor, TimeProvider clock) : IRequestHandler<DisableServiceIdentity>
{
    public ValueTask<Result> HandleAsync(IRequestContext<DisableServiceIdentity> context, CancellationToken ct)
    {
        var request = context.Request;
        var actor = WorkforceActor.From(context);
        var now = clock.GetUtcNow();
        return executor.ExecuteAsync(new ServiceIdentity(request.TenantId, request.ServiceIdentityId),
            identity => CommandFailureRequestAdapter.ToOutcome(identity.Disable(request.ExpectedRevision, request.Reason, actor, now)), context, ct);
    }
}
