using Cntryl.Portia;
using Badger.Features.Incidents.Rules;
using Badger.Features.Incidents.Services;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Services;
using Badger.Features.Providers.Rules;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Models;
using Badger.Features.Incidents.Commands;
namespace Badger.Features.Incidents.Handlers;

public sealed class RecordComplianceIncidentHandler(IncidentOperations operations) : IRequestHandler<RecordComplianceIncident>
{
    public ValueTask<Result> HandleAsync(IRequestContext<RecordComplianceIncident> context, CancellationToken ct)
    {
        var request = context.Request;
        if (RequestActor.IsSystem(context.Actor) || !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out _))
            return ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Forbidden, "An incident management operation requires a current Bdgrz member.")));
        var (member, display) = ClientServiceActor.Snapshot(context);
        return operations.ExecuteAsync(context, request.TenantId, request.ProgramId, request.IncidentId, request.IncidentId,
            nameof(RecordComplianceIncident), null, ActorReference.ForMember(member, display),
            (snapshot, operation, token) => ValueTask.FromResult(IncidentOperations.Outcome(snapshot.Rules.Record(request.Content, member, display, operation.AcceptedAt))), ct);
    }
}
