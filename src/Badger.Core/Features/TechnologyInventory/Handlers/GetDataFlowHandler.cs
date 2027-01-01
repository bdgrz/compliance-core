using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.TechnologyInventory.Services;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Work.Models;
using Badger.Features.TechnologyInventory.Aggregates;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.TechnologyInventory.Queries;
namespace Badger.Features.TechnologyInventory.Handlers;

public sealed class GetDataFlowHandler(IAggregateReader aggregates,
    TechnologyInventoryReadConsistency consistency,
    TechnologyInventoryRestrictedVisibility visibility)
    : IRequestHandler<GetDataFlow, DataFlowView>
{
    public async ValueTask<Result<DataFlowView>> HandleAsync(
        IRequestContext<GetDataFlow> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.MinimumRevision is < 1)
            return Result<DataFlowView>.Failure(new RequestError(RequestErrorKind.Validation,
                "The minimum data flow revision must be positive."));
        var userId = UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var subject)
            ? subject
            : Uuid.Empty;
        var source = await aggregates.HydrateAsync(new DataFlow(request.TenantId,
            request.DataFlowId), ct).ConfigureAwait(false);
        if (!source.IsCreated || !await visibility.CanReadFlowAsync(request.TenantId, userId,
                source.Id, source.Content?.Classification, ct).ConfigureAwait(false))
            return Result<DataFlowView>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The data flow was not found."));
        var flow = await consistency.GetFlowAsync(request.TenantId, request.DataFlowId,
            request.MinimumRevision, ct).ConfigureAwait(false);
        if (flow.IsSuccess && !await visibility.CanReadFlowAsync(request.TenantId, userId, flow.Value, ct)
                .ConfigureAwait(false))
            return Result<DataFlowView>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The data flow was not found."));
        var current = await aggregates.HydrateAsync(new DataFlow(request.TenantId,
            request.DataFlowId), ct).ConfigureAwait(false);
        if (!current.IsCreated || !await visibility.CanReadFlowAsync(request.TenantId, userId,
                current.Id, current.Content?.Classification, ct).ConfigureAwait(false))
            return Result<DataFlowView>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The data flow was not found."));
        if (!flow.IsSuccess)
            return flow;
        if (current.Revision != flow.Value.Revision)
            return Result<DataFlowView>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The data flow changed while it was being read. Retry the query.",
                isTransient: true));
        return flow;
    }
}
