using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Retention.Commands;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Readers;
namespace Badger.Features.Evidence.Models;

/// <summary>Independent access to one exact artifact; wider record visibility supplies no artifact authority.</summary>
sealed class EvidenceArtifactReadAccess(ITenantMembershipDirectoryReader memberships,
    IMemberAccessEligibility sourceMembers, ITenantActivity tenants, IAggregateReader reader,
    IAccessGrantScopePermissionAuthorizer permissions)
{
    public async ValueTask<Result> RequireAsync(IRequestContext context, Uuid tenantId, Uuid artifactId,
        CancellationToken ct)
    {
        if (RequestActor.IsSystem(context.Actor) ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId))
            return Result.Failure(new RequestError(RequestErrorKind.Unauthorized,
                "Artifact metadata requires a canonical personal Bdgrz identity."));
        return await RequireAsync(tenantId, userId, artifactId, ct).ConfigureAwait(false);
    }

    public async ValueTask<Result> RequireAsync(Uuid tenantId, Uuid userId, Uuid artifactId,
        CancellationToken ct)
    {
        var membership = await RequireMembershipAsync(tenantId, userId, ct).ConfigureAwait(false);
        if (!membership.IsSuccess)
            return membership;
        if (artifactId == Uuid.Empty)
            return Missing();
        var scope = new AccessGrantScope(AccessGrantScopeKind.SharedResource, artifactId, EvidenceArtifactResourceTypes.Artifact);
        return await permissions.IsAllowedAtAnyScopeAsync(tenantId, userId, RbacIds.Member(tenantId, userId),
            [scope], RbacPermissions.EvidenceArtifactRead, ct).ConfigureAwait(false) ? Result.Success : Missing();
    }

    /// <summary>Verifies current owning membership before discovering any protected artifact references.</summary>
    public async ValueTask<Result> RequireMembershipAsync(IRequestContext context, Uuid tenantId, CancellationToken ct)
    {
        if (RequestActor.IsSystem(context.Actor) || !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId))
            return Result.Failure(new RequestError(RequestErrorKind.Unauthorized,
                "Artifact metadata requires a canonical personal Bdgrz identity."));
        return await RequireMembershipAsync(tenantId, userId, ct).ConfigureAwait(false);
    }

    public async ValueTask<Result> RequireMembershipAsync(Uuid tenantId, Uuid userId,
        CancellationToken ct)
    {
        if (tenantId == Uuid.Empty || userId == Uuid.Empty)
            return Missing();
        var member = await memberships.GetAsync(tenantId.ToString(), userId, ct).ConfigureAwait(false);
        if (member is not { Affiliation: "client_personnel", IsSuspended: false, IsDeprovisioned: false } ||
            member.TenantId != tenantId || member.UserId != userId ||
            !await sourceMembers.IsEligibleAsync(tenantId, userId, ct).ConfigureAwait(false) ||
            !await tenants.IsActiveAsync(tenantId, ct).ConfigureAwait(false))
            return Missing();
        var current = await reader.HydrateAsync(new Member(tenantId, userId), ct).ConfigureAwait(false);
        if (current.UserId != userId || current.Id != RbacIds.Member(tenantId, userId) ||
            !current.IsRegistered || current.Affiliation != "client_personnel" || current.IsSuspended || current.IsDeprovisioned)
            return Missing();
        return Result.Success;
    }

    static Result Missing() => Result.Failure(new RequestError(RequestErrorKind.NotFound,
        "The artifact metadata was not found."));
}
