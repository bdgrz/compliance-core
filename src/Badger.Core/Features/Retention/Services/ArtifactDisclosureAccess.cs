using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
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
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Retention.Contracts;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Retention.Commands;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.Retention.Services;

/// <summary>Requires both exact-artifact read access and a distinct disclosure grant.</summary>
sealed class ArtifactDisclosureAccess(IAccessGrantScopePermissionAuthorizer permissions)
    : IRequestAuthorizer<IArtifactDisclosureRequest>
{
    public ValueTask<Result> AuthorizeAsync(IRequestContext<IArtifactDisclosureRequest> context,
        CancellationToken ct) => RequireAsync(context, context.Request.TenantId,
        context.Request.ArtifactId, ct);

    public async ValueTask<Result> RequireAsync(IRequestContext context, Uuid tenantId,
        Uuid artifactId, CancellationToken ct)
    {
        if (RequestActor.IsSystem(context.Actor) ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId))
            return Result.Failure(new RequestError(RequestErrorKind.Unauthorized,
                "Artifact disclosure requires a personal Bdgrz identity."));
        if (tenantId == Uuid.Empty || artifactId == Uuid.Empty)
            return Missing();
        var memberId = RbacIds.Member(tenantId, userId);
        var scope = new AccessGrantScope(AccessGrantScopeKind.SharedResource, artifactId,
            EvidenceArtifactResourceTypes.Artifact);
        var canRead = await permissions.IsAllowedAtAnyScopeAsync(tenantId, userId, memberId,
            [scope], RbacPermissions.EvidenceArtifactRead, ct).ConfigureAwait(false);
        if (!canRead)
            return Missing();
        var canDisclose = await permissions.IsAllowedAtAnyScopeAsync(tenantId, userId, memberId,
            [scope], RbacPermissions.EvidenceArtifactDisclose, ct).ConfigureAwait(false);
        return canDisclose ? Result.Success : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
            "The member lacks separate authorization to disclose this artifact."));
    }

    static Result Missing() => Result.Failure(new RequestError(RequestErrorKind.NotFound,
        "The artifact disclosure was not found."));
}
