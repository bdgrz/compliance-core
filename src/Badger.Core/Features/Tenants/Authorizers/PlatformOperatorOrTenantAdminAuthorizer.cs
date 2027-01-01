using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Retention.Commands;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Readers;
using Badger.Features.Work.Commands;
namespace Badger.Features.Tenants.Authorizers;

/// <summary>
///     Tenant-address changes are available to platform operators and to active Org Admins of
///     the target tenant. This does not grant platform-level or business-record access.
/// </summary>
sealed class PlatformOperatorOrTenantAdminAuthorizer(
    IPlatformOperatorAccess operators,
    ITenantMembershipDirectoryReader memberships,
    ITenantActivity tenants,
    IPermissionAuthorizer permissions, IAggregateReader? reader = null)
    : IRequestAuthorizer<IPlatformOperatorOrTenantAdminRequest>
{
    public async ValueTask<Result> AuthorizeAsync(
        IRequestContext<IPlatformOperatorOrTenantAdminRequest> context,
        CancellationToken ct)
    {
        if (RequestActor.IsSystem(context.Actor))
            return Result.Success;
        if (!UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId))
            return Result.Failure(new RequestError(RequestErrorKind.Unauthorized,
                "Organization address changes require a Bdgrz user identity."));
        if (await operators.IsOperatorAsync(userId, ct).ConfigureAwait(false))
            return Result.Success;

        var tenantId = context.Request.TenantId;
        // Initial address recovery belongs to the authenticated creator, before tenant-wide access exists.
        // The source owner admits only a rejected first claim with no other claim pending.
        if (context.Request is Badger.Features.Tenants.Commands.ChangeTenantSlug && reader is not null)
        {
            var tenant = await reader.HydrateAsync(new Tenant(tenantId), ct).ConfigureAwait(false);
            if (tenant.NeedsCreatorActivation && !tenant.IsSuspended && !tenant.IsOffboarding)
                return tenant.WasRegisteredByCreator(userId)
                    ? Result.Success
                    : Result.Failure(new RequestError(RequestErrorKind.NotFound, "The tenant was not found."));
        }
        var membership = await memberships.GetAsync(tenantId.ToString(), userId, ct)
            .ConfigureAwait(false);
        if (membership is null)
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Only an active Org Admin or platform operator may change this organization address."));
        if (membership.IsSuspended || membership.IsDeprovisioned)
            return Result.Failure(new RequestError(RequestErrorKind.NotFound,
                "The tenant was not found."));
        if (membership.Affiliation == "firm_staff" &&
            !await PrimaryOrgAdminAuthority.IsCurrentAsync(reader, tenantId, userId, ct).ConfigureAwait(false))
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Firm staff require an accepted engagement to access client work."));
        if (!await tenants.IsActiveAsync(tenantId, ct).ConfigureAwait(false))
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "The tenant is not active."));

        var memberId = RbacIds.Member(tenantId, userId);
        return await permissions.IsAllowedAsync(tenantId, userId, memberId,
                RbacPermissions.TenantRbacManage, ct)
            .ConfigureAwait(false)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "The actor may not manage this tenant's RBAC."));
    }
}
