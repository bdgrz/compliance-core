using Cntryl.Portia;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditPopulations.Commands;
namespace Badger.Features.AuditPopulations.Handlers;

public sealed class AmendAuditPopulationHandler(AuditPopulationMutations mutations) : IRequestHandler<AmendAuditPopulation>
{
    public ValueTask<Result> HandleAsync(IRequestContext<AmendAuditPopulation> context, CancellationToken ct) =>
        mutations.ExecuteAsync(context, ct);
}
