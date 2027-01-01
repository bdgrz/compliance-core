using Cntryl.Portia;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Evidence.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Services;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Versioning.Services;

namespace Badger.Features.Evidence.Handlers;

sealed class ChangeArtifactHandlingClassHandler(IAggregateExecutor executor,
    EvidenceArtifactReadAccess artifacts, IAccessGrantRolePermissionAuthorizer roles, TimeProvider clock)
    : IRequestHandler<ChangeArtifactHandlingClass>
{
    public async ValueTask<Result> HandleAsync(IRequestContext<ChangeArtifactHandlingClass> context, CancellationToken ct)
    {
        var request = context.Request;
        var allowed = await artifacts.RequireAsync(context, request.TenantId, request.ArtifactId, ct).ConfigureAwait(false);
        if (!allowed.IsSuccess)
            return allowed;
        UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var user);
        var member = RbacIds.Member(request.TenantId, user);
        if (!await roles.IsAllowedAsOrganizationRoleAsync(request.TenantId, user, member,
                BuiltInRbac.ComplianceManagementRoleId(request.TenantId), EvidenceArtifactPermissions.ChangeHandlingClass, ct)
                .ConfigureAwait(false))
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Changing a shared artifact handling class requires a current organization Compliance Lead."));
        var actor = ActorReference.ForMember(member, UserIdentityClaims.BdgrzDisplay(context.Actor, user));
        var at = clock.GetUtcNow();
        return await executor.ExecuteAsync(new EvidenceArtifact(request.TenantId, request.ArtifactId, request.CommandId),
            artifact => CommandFailureRequestAdapter.ToOutcome(artifact.ChangeHandlingClass(request, actor, at)), context, ct)
            .ConfigureAwait(false);
    }
}
