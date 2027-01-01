using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Contracts;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Retention.Commands;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Readers;
using Badger.Features.Work.Commands;
using Badger.Features.TechnologyInventory.Commands;
namespace Badger.Features.TechnologyInventory.Authorizers;

sealed class TechnologyInventoryAuthorizer(ITenantMembershipDirectoryReader memberships,
    ITenantActivity tenants, IPermissionAuthorizer permissions,
    IAccessGrantScopePermissionAuthorizer? scopedPermissions = null,
    IAccessGrantRolePermissionAuthorizer? rolePermissions = null)
    : IRequestAuthorizer<ITechnologyInventoryRequest>
{
    // Technology inventory has its own permission so its scoped authorization can evolve
    // independently from the application inventory.
    public async ValueTask<Result> AuthorizeAsync(
        IRequestContext<ITechnologyInventoryRequest> context, CancellationToken ct)
    {
        if (!UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId))
            return Result.Failure(new RequestError(RequestErrorKind.Unauthorized,
                "The technology inventory requires a Bdgrz user identity."));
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
        var memberId = RbacIds.Member(tenantId, userId);
        if (context.Request is ReviseInformationAsset)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "Use the named information asset details, classification, owner or retirement action."));
        if (context.Request is ITechnologyInventoryLeadWriteRequest)
            return rolePermissions is not null &&
                await rolePermissions.IsAllowedAsOrganizationRoleAsync(tenantId, userId, memberId,
                    BuiltInRbac.ComplianceManagementRoleId(tenantId), RbacPermissions.TechnologyInventoryManage, ct)
                    .ConfigureAwait(false)
                ? Result.Success
                : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                    "This inventory action requires a current tenant Compliance Lead."));
        if (await permissions.IsAllowedAsync(tenantId, userId, memberId,
                RbacPermissions.TechnologyInventoryManage, ct).ConfigureAwait(false))
            return Result.Success;
        if (context.Request is ITechnologyInventoryReadRequest && scopedPermissions is not null &&
            await scopedPermissions.IsAllowedAtAnyTechnologyInventoryScopeAsync(tenantId,
                userId, memberId, RbacPermissions.TechnologyInventoryManage, ct)
                .ConfigureAwait(false))
            return Result.Success;
        return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
            "The actor may not inspect or manage the technology inventory."));
    }
}
