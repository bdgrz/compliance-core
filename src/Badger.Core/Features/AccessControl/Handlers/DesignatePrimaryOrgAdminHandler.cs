using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Services;
using Badger.Features.Tenants.Aggregates;
using Cntryl.Portia;
namespace Badger.Features.AccessControl.Handlers;

public sealed class DesignatePrimaryOrgAdminHandler(IAggregateExecutor executor, IAggregateReader reader)
    : IRequestHandler<DesignatePrimaryOrgAdmin>
{
    public async ValueTask<Result> HandleAsync(IRequestContext<DesignatePrimaryOrgAdmin> context, CancellationToken ct)
    {
        var request = context.Request;
        var tenant = await reader.HydrateAsync(new Tenant(request.TenantId), ct).ConfigureAwait(false);
        if (RequestActor.IsSystem(context.Actor) && request.UserId != tenant.OwnerUserId)
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden, "Bootstrap can designate only the organization's creator."));
        return await executor.ExecuteAsync(new PrimaryOrgAdmins(request.TenantId, request.CommandId),
            owner => AggregateOutcome.CommitOnSuccess(
                !owner.HasDesignation(request.CommandId) && (!tenant.IsRegistered || tenant.IsSuspended || tenant.IsOffboarding)
                    ? Result.Failure(new RequestError(RequestErrorKind.Conflict, "The organization cannot designate a primary administrator."))
                    : owner.Designate(request.CommandId, request.UserId,
                        request.MembershipEpisodeId, RbacOperationActor.From(context.Actor))), context, ct).ConfigureAwait(false);
    }
}
