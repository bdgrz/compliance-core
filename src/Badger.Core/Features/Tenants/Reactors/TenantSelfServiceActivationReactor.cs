using Cntryl.Portia;
using Microsoft.Extensions.Logging;
using Badger.Features.AccessControl.Services;
using Badger.Features.Tenants.Rules;
using Badger.Features.Tenants.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Features.Tenants.Reactors;

public sealed partial class TenantSelfServiceActivationReactor(IAggregateReader reader, IRequestBus bus, ILogger<TenantSelfServiceActivationReactor> logger,
    TenantActivationPolicy? policy = null)
    : IReactor,
      IReactorHandler<PrimaryOrgAdminDesignated>
{
    readonly TenantActivationPolicy _policy = policy ?? TenantActivationPolicy.Default;

    public ValueTask<Result> HandleAsync(IReactorContext<PrimaryOrgAdminDesignated> context, CancellationToken ct) =>
        _policy.ReactAsync(nameof(TenantSelfServiceActivationReactor), context.Trigger.TenantId,
            context.Trigger, logger, token => ReactAsync(context, token), ct);

    async ValueTask<Result> ReactAsync(IReactorContext<PrimaryOrgAdminDesignated> context, CancellationToken ct)
    {
        var assignment = context.Trigger;
        var tenant = await reader.HydrateAsync(new Tenant(assignment.TenantId), ct);
        if (!tenant.CanActivateCreator ||
            assignment.UserId != tenant.OwnerUserId)
            return Result.Success;
        var reactionOutcome1 = await _policy.SendActivationAsync(bus,
            TenantActivationEffects.Activate(assignment.Metadata.EventId, assignment.TenantId, tenant.OwnerUserId), context, logger, ct);
        if (!reactionOutcome1.IsSuccess)
            return reactionOutcome1;
        return Result.Success;
    }
}
