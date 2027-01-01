using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Cntryl.Portia;
namespace Badger.Features.AccessControl.Reactors;

public sealed partial class PrimaryMemberOutcomeReactor(IRequestBus bus)
    : IReactor,
      IReactorHandler<MemberMarkedPrimary>, IReactorHandler<MemberPrimaryMarkRefused>
{
    public ValueTask<Result> HandleAsync(IReactorContext<MemberMarkedPrimary> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        return bus.SendAsync(new RecordPrimaryMarkOutcome(ev.TenantId, ev.UserId, ev.MembershipEpisodeId, ev.DesignationId), context, ct);
    }
    public ValueTask<Result> HandleAsync(IReactorContext<MemberPrimaryMarkRefused> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        return bus.SendAsync(new RecordPrimaryMarkOutcome(ev.TenantId, ev.UserId, ev.MembershipEpisodeId, ev.DesignationId), context, ct);
    }
}
