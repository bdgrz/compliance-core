using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Cntryl.Portia;
namespace Badger.Features.AccessControl.Reactors;

public sealed partial class PrimaryOrgAdminReactor(IRequestBus bus)
    : IReactor,
      IReactorHandler<PrimaryOrgAdminDesignationRequested>, IReactorHandler<PrimaryOrgAdminReleased>
{
    public ValueTask<Result> HandleAsync(IReactorContext<PrimaryOrgAdminDesignationRequested> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        return bus.SendAsync(new MarkMemberPrimary(ev.TenantId, ev.UserId, ev.MembershipEpisodeId, ev.DesignationId), context, ct);
    }
    public ValueTask<Result> HandleAsync(IReactorContext<PrimaryOrgAdminReleased> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        return bus.SendAsync(new UnmarkMemberPrimary(ev.TenantId, ev.UserId, ev.MembershipEpisodeId, ev.DesignationId), context, ct);
    }
}
