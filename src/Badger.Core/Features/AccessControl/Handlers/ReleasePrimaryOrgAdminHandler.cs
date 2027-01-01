using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Services;
using Badger.Features.Tenants.Aggregates;
using Cntryl.Portia;
namespace Badger.Features.AccessControl.Handlers;

public sealed class ReleasePrimaryOrgAdminHandler(IAggregateExecutor executor) : IRequestHandler<ReleasePrimaryOrgAdmin>
{
    public ValueTask<Result> HandleAsync(IRequestContext<ReleasePrimaryOrgAdmin> context, CancellationToken ct)
    {
        if (RequestActor.IsSystem(context.Actor))
            return ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Forbidden, "A member must release the primary administrator.")));
        var request = context.Request;
        return executor.ExecuteAsync(new PrimaryOrgAdmins(request.TenantId, request.CommandId),
            owner => AggregateOutcome.CommitOnSuccess(owner.Release(request.CommandId, request.UserId,
                request.DesignationId, request.Reason, RbacOperationActor.From(context.Actor))), context, ct);
    }
}
