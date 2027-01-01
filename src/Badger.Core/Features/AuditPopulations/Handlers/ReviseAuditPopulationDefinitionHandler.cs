using Cntryl.Portia;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditPopulations.Commands;
namespace Badger.Features.AuditPopulations.Handlers;

public sealed class ReviseAuditPopulationDefinitionHandler(AuditPopulationMutations mutations) : IRequestHandler<ReviseAuditPopulationDefinition>
{
    public ValueTask<Result> HandleAsync(IRequestContext<ReviseAuditPopulationDefinition> context, CancellationToken ct) =>
        mutations.ExecuteAsync(context, ct);
}
