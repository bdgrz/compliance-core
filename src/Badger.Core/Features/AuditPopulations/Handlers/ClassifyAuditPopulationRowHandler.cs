using Cntryl.Portia;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditPopulations.Commands;
namespace Badger.Features.AuditPopulations.Handlers;

public sealed class ClassifyAuditPopulationRowHandler(AuditPopulationMutations mutations) : IRequestHandler<ClassifyAuditPopulationRow>
{
    public ValueTask<Result> HandleAsync(IRequestContext<ClassifyAuditPopulationRow> context, CancellationToken ct) =>
        mutations.ExecuteAsync(context, ct);
}
