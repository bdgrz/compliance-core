using Cntryl.Portia;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Evidence.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.UserIdentities.Services;

namespace Badger.Features.Evidence.Handlers;

sealed class ReviewEvidenceRedactionHandler(EvidenceRedactionOperations operations,
    IAccessGrantRolePermissionAuthorizer roles) : IRequestHandler<ReviewEvidenceRedaction, EvidenceRedactionView>
{
    public async ValueTask<Result<EvidenceRedactionView>> HandleAsync(IRequestContext<ReviewEvidenceRedaction> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (RequestActor.IsSystem(context.Actor) || !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var user) ||
            !await roles.IsAllowedAsOrganizationRoleAsync(request.TenantId, user, RbacIds.Member(request.TenantId, user),
                BuiltInRbac.ComplianceManagementRoleId(request.TenantId), RbacPermissions.EvidenceRedactionApprove, ct)
                .ConfigureAwait(false))
            return Result<EvidenceRedactionView>.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Redaction review requires a current organization Compliance Lead."));
        return await operations.ReviewAsync(context, ct).ConfigureAwait(false);
    }
}
