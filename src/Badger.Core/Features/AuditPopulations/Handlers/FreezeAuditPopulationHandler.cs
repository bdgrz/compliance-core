using Cntryl.Portia;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditPopulations.Commands;
namespace Badger.Features.AuditPopulations.Handlers;

public sealed class FreezeAuditPopulationHandler(AuditPopulationMutations mutations) : IRequestHandler<FreezeAuditPopulation>
{
    public ValueTask<Result> HandleAsync(IRequestContext<FreezeAuditPopulation> context, CancellationToken ct) =>
        mutations.ExecuteAsync(context, ct);
}
