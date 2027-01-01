using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Workforce.Contracts;
using Badger.Features.Workforce.Commands;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Retention.Commands;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Readers;
using Badger.Features.Work.Commands;
namespace Badger.Features.Workforce.Authorizers;

sealed class WorkforceAuthorizer(ITenantMembershipDirectoryReader memberships,
    ITenantActivity tenants, IPermissionAuthorizer permissions, IAggregateReader? reader = null,
    TimeProvider? clock = null)
    : IRequestAuthorizer<IWorkforceRequest>
{
    // Field restriction (M0-D06) applies once restricted workforce fields exist.
    public async ValueTask<Result> AuthorizeAsync(IRequestContext<IWorkforceRequest> context,
        CancellationToken ct)
    {
        if (context.Request is ApplyPersonMemberLink or ConcludeMemberPersonLink)
            return RequestActor.IsSystem(context.Actor) ? Result.Success : Result.Failure(new RequestError(
                RequestErrorKind.Forbidden, "Only committed member association reactions may apply internal link commands."));
        if (!UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId))
            return Result.Failure(new RequestError(RequestErrorKind.Unauthorized,
                "The workforce roster requires a Bdgrz user identity."));
        var tenantId = context.Request.TenantId;
        var membership = await memberships.GetAsync(tenantId.ToString(), userId, ct)
            .ConfigureAwait(false);
        if (membership is null || membership.IsSuspended || membership.IsDeprovisioned)
            return Result.Failure(new RequestError(RequestErrorKind.NotFound,
                "The tenant was not found."));
        if (membership.Affiliation == "firm_staff")
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Firm staff require an accepted engagement to access client work."));
        if (!await tenants.IsActiveAsync(tenantId, ct).ConfigureAwait(false))
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "The tenant is not active."));
        if (context.Request is ReviewServiceIdentity review)
        {
            if (context.Invocation is not HttpInvocation || RequestActor.IsSystem(context.Actor))
                return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                    "A service identity review requires a personal HTTP invocation."));
            var allowed = reader is not null
                ? await ServiceIdentityReviewAccess.IsAllowedAsync(reader, permissions, tenantId,
                    await reader.HydrateAsync(new ServiceIdentity(tenantId, review.ServiceIdentityId), ct).ConfigureAwait(false),
                    userId, DateOnly.FromDateTime((clock ?? TimeProvider.System).GetUtcNow().UtcDateTime), ct).ConfigureAwait(false)
                : await permissions.IsAllowedAsync(tenantId, userId, RbacIds.Member(tenantId, userId),
                    ServiceIdentityPermissions.Review, ct).ConfigureAwait(false);
            return allowed ? Result.Success : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Only the current owner or an authorized service identity reviewer may review this identity."));
        }
        var permission = context.Request switch
        {
            RecordServiceIdentity => ServiceIdentityPermissions.Record,
            ChangeServiceIdentityOwner or ChangeServiceIdentityPurpose or DisableServiceIdentity or
                EnableServiceIdentity or RetireServiceIdentity => ServiceIdentityPermissions.Manage,
            _ => RbacPermissions.WorkforceManage,
        };
        return await permissions.IsAllowedAsync(tenantId, userId,
                RbacIds.Member(tenantId, userId), permission, ct)
            .ConfigureAwait(false)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                permission == RbacPermissions.WorkforceManage
                    ? "The actor may not inspect or manage the workforce roster."
                    : "The actor may not perform this workforce action."));
    }
}
