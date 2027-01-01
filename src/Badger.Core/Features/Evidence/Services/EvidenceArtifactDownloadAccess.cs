using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AdvisorCollaboration.Models;
using Badger.Features.Evidence.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Evidence.Services;

/// <summary>Requires an exact artifact read grant before issuing any content delivery location.</summary>
sealed class EvidenceArtifactDownloadAccess(IAccessGrantScopePermissionAuthorizer permissions,
    IAdvisorSharedSourceAuthorization? advisorSources = null,
    IAdvisorRecordVersionResolver? sourceVersions = null)
    : IRequestAuthorizer<IssueArtifactDownload>
{
    public ValueTask<Result> AuthorizeAsync(IRequestContext<IssueArtifactDownload> context,
        CancellationToken ct) => RequireAsync(context, context.Request.TenantId,
        context.Request.ArtifactId, context.Request.ProgramId,
        context.Request.AdvisorHandoffId, context.Request.SelectedSource, ct);

    public async ValueTask<Result> RequireAsync(IRequestContext context, Uuid tenantId,
        Uuid artifactId, CancellationToken ct) => await RequireAsync(context, tenantId,
        artifactId, null, null, null, ct).ConfigureAwait(false);

    public async ValueTask<Result> RequireAsync(IRequestContext context, Uuid tenantId,
        Uuid artifactId, Uuid? programId, Uuid? handoffId,
        AdvisorRecordVersion? selectedSource, CancellationToken ct)
    {
        if (RequestActor.IsSystem(context.Actor) ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId))
            return Result.Failure(new RequestError(RequestErrorKind.Unauthorized,
                "Artifact download requires a personal Bdgrz identity."));
        if (tenantId == Uuid.Empty || artifactId == Uuid.Empty)
            return Missing();
        if (programId is not null || handoffId is not null || selectedSource is not null)
        {
            if (programId is not { } scopedProgram || scopedProgram == Uuid.Empty ||
                handoffId is not { } activeHandoff || activeHandoff == Uuid.Empty ||
                selectedSource is not { IsSupported: true, SourceKind: AdvisorRecordVersion.EvidenceArtifactKind } source ||
                source.RecordId != artifactId || advisorSources is null || sourceVersions is null ||
                !await advisorSources.CanReadSelectedSourceAsync(tenantId, scopedProgram,
                    activeHandoff, source, userId, ct).ConfigureAwait(false))
                return Missing();
            var exactSource = await sourceVersions.RequireRetainedAsync(tenantId, scopedProgram,
                [source], ct).ConfigureAwait(false);
            return exactSource.IsSuccess ? Result.Success : Result.Failure(exactSource.Error);
        }
        var scope = new AccessGrantScope(AccessGrantScopeKind.SharedResource, artifactId,
            EvidenceArtifactResourceTypes.Artifact);
        return await permissions.IsAllowedAtAnyScopeAsync(tenantId, userId,
                RbacIds.Member(tenantId, userId), [scope], RbacPermissions.EvidenceArtifactRead, ct)
            .ConfigureAwait(false)
            ? Result.Success
            : Missing();
    }

    static Result Missing() => Result.Failure(new RequestError(RequestErrorKind.NotFound,
        "The artifact was not found or the actor lacks its exact read grant."));
}
