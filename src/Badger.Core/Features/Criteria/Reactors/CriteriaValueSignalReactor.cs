using Badger.Features.Criteria.Events;
using Badger.Features.Criteria.Processes;
using Cntryl.Portia;

namespace Badger.Features.Criteria.Reactors;

/// <summary>Durably schedules each value proposal without waiting for its outcome.</summary>
public sealed partial class CriteriaValueSignalReactor(CriteriaValueSignalIntake intake)
    : IReactor,
      IReactorHandler<CriteriaEditionValueProposed>
{
    public ValueTask<Result> HandleAsync(IReactorContext<CriteriaEditionValueProposed> context, CancellationToken ct) =>
        intake.AcceptAsync(context.Source.Stream, context.Source.ResourceOffset, context.Trigger, ct);
}
