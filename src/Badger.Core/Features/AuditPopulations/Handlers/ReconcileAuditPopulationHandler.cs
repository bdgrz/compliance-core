using Cntryl.Portia;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditPopulations.Commands;
namespace Badger.Features.AuditPopulations.Handlers;

public sealed class ReconcileAuditPopulationHandler(AuditPopulationMutations mutations) : IRequestHandler<ReconcileAuditPopulation>
{
    public ValueTask<Result> HandleAsync(IRequestContext<ReconcileAuditPopulation> context, CancellationToken ct) =>
        mutations.ExecuteAsync(context, ct);
}
