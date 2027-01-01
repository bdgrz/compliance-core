using Cntryl.Portia;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditPopulations.Commands;
namespace Badger.Features.AuditPopulations.Handlers;

public sealed class RecordAuditPopulationFactsHandler(AuditPopulationMutations mutations) : IRequestHandler<RecordAuditPopulationFacts>
{
    public ValueTask<Result> HandleAsync(IRequestContext<RecordAuditPopulationFacts> context, CancellationToken ct) =>
        mutations.ExecuteAsync(context, ct);
}
