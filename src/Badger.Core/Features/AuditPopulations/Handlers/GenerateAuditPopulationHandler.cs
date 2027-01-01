using Cntryl.Portia;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditPopulations.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.AuditPopulations.Commands;
namespace Badger.Features.AuditPopulations.Handlers;

public sealed class GenerateAuditPopulationHandler(AuditPopulationMutations mutations,
    TimeProvider clock) : IRequestHandler<GenerateAuditPopulation>
{
    public async ValueTask<Result> HandleAsync(IRequestContext<GenerateAuditPopulation> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (!AuditPopulationCommandActor.TryGet(context.Actor, context.Invocation, request.TenantId,
                out var actorMemberId, out var actorDisplay))
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Starting audit population collection requires a personal HTTP actor."));

        return await mutations.GenerateAsync(context, actorMemberId, actorDisplay, clock, ct).ConfigureAwait(false);
    }
}
