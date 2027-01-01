using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AuditPopulations.Events;
using Badger.Features.Operations.Events;
namespace Badger.Features.Operations.Projections;

public interface IObservationPeriodDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(ObservationPeriodStarted fact, CancellationToken ct = default);
    ValueTask ApplyAsync(ObservationPeriodCloseFrozen fact, CancellationToken ct = default);
    ValueTask ApplyAsync(TypeIIPeriodCloseAmended fact, CancellationToken ct = default);
}
