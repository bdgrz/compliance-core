using Cntryl.Portia;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditPopulations.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.AuditPopulations.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Operations.Readers;
namespace Badger.Features.AuditPopulations.Handlers;

public sealed class DefineAuditPopulationHandler(AuditPopulationMutations mutations,
    TypeIIPeriodReader periods, TimeProvider clock) : IRequestHandler<DefineAuditPopulation>
{
    public async ValueTask<Result> HandleAsync(IRequestContext<DefineAuditPopulation> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (!AuditPopulationCommandActor.TryGet(context.Actor, context.Invocation, request.TenantId,
                out var actorMemberId, out var actorDisplay))
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Defining an audit population requires a personal HTTP actor."));

        return await mutations.DefineAsync(context, actorMemberId, actorDisplay, periods, clock, ct).ConfigureAwait(false);
    }
}
