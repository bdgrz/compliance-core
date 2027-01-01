using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Operations.Readers;
using Badger.Features.AuditPopulations.Events;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Events;
using Badger.Features.Operations.Projections;
namespace Badger.Features.Operations.Projectors;

public sealed partial class ObservationPeriodDirectoryProjector(IObservationPeriodDirectoryProjection projection)
    : IProjector,
    IProjectorHandler<ObservationPeriodStarted>, IProjectorHandler<ObservationPeriodCloseFrozen>, IProjectorHandler<TypeIIPeriodCloseAmended>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<ObservationPeriodStarted> context, CancellationToken ct)
    {
        var fact = context.Trigger;
        await projection.ApplyAsync(fact, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<ObservationPeriodCloseFrozen> context, CancellationToken ct)
    {
        var fact = context.Trigger;
        await projection.ApplyAsync(fact, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IProjectorContext<TypeIIPeriodCloseAmended> context, CancellationToken ct)
    {
        var fact = context.Trigger;
        await projection.ApplyAsync(fact, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
