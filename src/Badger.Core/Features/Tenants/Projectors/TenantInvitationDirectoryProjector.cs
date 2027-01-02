using Cntryl.Portia;
using Badger.Features.Tenants.Events;
using Badger.Features.Tenants.Projections;
namespace Badger.Features.Tenants.Projectors;

public sealed partial class TenantInvitationDirectoryProjector(
    ITenantInvitationDirectoryProjection projection)
    : IProjector,
      IProjectorHandler<TenantMemberInvited>, IProjectorHandler<TenantInvitationAccepted>,
      IProjectorHandler<TenantInvitationAcceptanceRefused>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<TenantMemberInvited> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<TenantInvitationAccepted> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<TenantInvitationAcceptanceRefused> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        await projection.ApplyAsync(ev, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
