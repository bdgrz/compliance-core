using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Versioning.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Evidence.Models;
using Badger.Features.Exports.Aggregates;
using Badger.Features.Exports.Commands;
namespace Badger.Features.Exports.Handlers;

public sealed class RecordClientExportDeliveryHandler(IAggregateExecutor executor,
    TimeProvider clock) : IRequestHandler<RecordClientExportDelivery>
{
    public async ValueTask<Result> HandleAsync(IRequestContext<RecordClientExportDelivery> context,
        CancellationToken ct)
    {
        if (context.Invocation is not HttpInvocation || RequestActor.IsSystem(context.Actor) ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId))
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Client export delivery requires a personal HTTP decision."));

        var request = context.Request;
        var now = clock.GetUtcNow();
        if (request.TenantId == Uuid.Empty || request.ExportId == Uuid.Empty ||
            request.ExpectedRevision <= 0 || request.DeliveredAt == default || request.DeliveredAt > now)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "Client export delivery requires a valid export revision and a recorded delivery time no later than now."));

        var actorMemberId = RbacIds.Member(request.TenantId, userId);
        var actorDisplay = UserIdentityClaims.BdgrzDisplay(context.Actor, userId);
        return await executor.ExecuteAsync(new ClientExport(request.TenantId, request.ExportId), export =>
                CommandFailureRequestAdapter.ToOutcome(export.Deliver(request.ExpectedRevision,
                    request.Recipient, request.DeliveryReference, actorMemberId, actorDisplay,
                    request.DeliveredAt)), context, ct)
            .ConfigureAwait(false);
    }
}
