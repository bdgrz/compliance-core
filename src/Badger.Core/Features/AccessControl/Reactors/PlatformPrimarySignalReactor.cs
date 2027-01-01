using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Processes;
using Cntryl.Portia;

namespace Badger.Features.AccessControl.Reactors;

/// <summary>Schedules each primary seat signal independently before checkpointing it.</summary>
public sealed partial class PlatformPrimarySignalReactor(PlatformPrimarySignalIntake intake)
    : IReactor,
      IReactorHandler<PrimaryPlatformOperatorSeatReserved>, IReactorHandler<PrimaryPlatformOperatorSeatReleased>
{
    public ValueTask<Result> HandleAsync(IReactorContext<PrimaryPlatformOperatorSeatReserved> context, CancellationToken ct) =>
        intake.AcceptAsync(context.Source.Stream, context.Source.ResourceOffset, context.Trigger, ct);
    public ValueTask<Result> HandleAsync(IReactorContext<PrimaryPlatformOperatorSeatReleased> context, CancellationToken ct) =>
        intake.AcceptAsync(context.Source.Stream, context.Source.ResourceOffset, context.Trigger, ct);
}
