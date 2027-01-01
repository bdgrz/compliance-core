using Badger.Features.Criteria.Events;
using Badger.Features.Criteria.Processes;
using Cntryl.Portia;

namespace Badger.Features.Criteria.Reactors;

/// <summary>Durably schedules proposal identity; decisions retry independently.</summary>
public sealed partial class CriteriaEntrySignalReactor(CriteriaEntrySignalIntake intake)
    : IReactor,
      IReactorHandler<CriterionChangeProposed>, IReactorHandler<CriterionSeedProposed>
{
    public ValueTask<Result> HandleAsync(IReactorContext<CriterionChangeProposed> context, CancellationToken ct) =>
        intake.AcceptAsync(context.Source.Stream, context.Source.ResourceOffset, context.Trigger, ct);

    public ValueTask<Result> HandleAsync(IReactorContext<CriterionSeedProposed> context, CancellationToken ct) =>
        intake.AcceptAsync(context.Source.Stream, context.Source.ResourceOffset, context.Trigger, ct);
}
