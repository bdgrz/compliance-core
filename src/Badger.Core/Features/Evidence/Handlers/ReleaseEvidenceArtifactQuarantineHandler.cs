using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Artifacts.Contracts;
using Badger.Features.Artifacts.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Versioning.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Evidence.Commands;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Evidence.Handlers;

sealed class ReleaseEvidenceArtifactQuarantineHandler(IAggregateExecutor executor,
    IAggregateReader reader, IArtifactInspector inspector,
    EvidenceArtifactStorageReconciler reconciler, TimeProvider clock)
    : IRequestHandler<ReleaseEvidenceArtifactQuarantine>
{
    public async ValueTask<Result> HandleAsync(
        IRequestContext<ReleaseEvidenceArtifactQuarantine> context, CancellationToken ct)
    {
        if (context.Invocation is not HttpInvocation || RequestActor.IsSystem(context.Actor) ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var user))
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Quarantine release requires a personal HTTP decision."));

        var request = context.Request;
        var actor = ActorReference.ForMember(RbacIds.Member(request.TenantId, user),
            UserIdentityClaims.BdgrzDisplay(context.Actor, user));
        var artifact = await reader.HydrateAsync(new EvidenceArtifact(request.TenantId,
            request.ArtifactId), ct).ConfigureAwait(false);
        if (!artifact.IsCreated)
            return Result.Failure(new RequestError(RequestErrorKind.NotFound,
                "The evidence artifact was not found in this tenant."));

        if (artifact.QuarantineRelease is { } prior)
        {
            if (prior.RequestId != context.RequestId || prior.Rationale != request.Rationale.Trim() ||
                prior.DecidedBy != actor)
                return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                    "The quarantine release decision is immutable."));
            return await ReconcileAsync(request.TenantId, request.ArtifactId, ct)
                .ConfigureAwait(false);
        }
        if (artifact.Revision != request.ExpectedRevision)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The evidence artifact changed before its quarantine release was decided."));
        if (artifact.State != EvidenceArtifactStates.Quarantined ||
            artifact.StateReason != EvidenceArtifactStates.Malware)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "Only malware-quarantined evidence can be released."));
        if (artifact.ContentSha256 is not { Length: 64 } sha || artifact.ContentLength is not { } length)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The quarantined evidence has no canonical content identity."));

        var reference = new ArtifactContentReference(request.TenantId, sha, length);
        var rescan = await inspector.InspectAsync(reference, ct).ConfigureAwait(false);
        if (rescan.State != ArtifactInspectionState.Clean)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "A quarantine can be released only after a clean rescan."));
        var rescannedAt = clock.GetUtcNow();
        var current = await reader.HydrateAsync(new EvidenceArtifact(request.TenantId,
            request.ArtifactId), ct).ConfigureAwait(false);
        if (current.Revision != artifact.Revision || current.ContentSha256 != sha ||
            current.ContentLength != length || current.State != EvidenceArtifactStates.Quarantined)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The evidence artifact changed during its rescan.", isTransient: true));

        var result = await executor.ExecuteAsync(new EvidenceArtifact(request.TenantId,
                request.ArtifactId), candidate => CommandFailureRequestAdapter.ToOutcome(
                candidate.ReleaseQuarantine(request.ExpectedRevision, context.RequestId, rescannedAt,
                    request.Rationale, actor, clock.GetUtcNow())), context, ct).ConfigureAwait(false);
        if (!result.IsSuccess)
            return result;
        return await ReconcileAsync(request.TenantId, request.ArtifactId, ct).ConfigureAwait(false);
    }

    async ValueTask<Result> ReconcileAsync(Uuid tenantId, Uuid artifactId, CancellationToken ct)
    {
        var reconciled = await reconciler.ReconcileAsync(tenantId, artifactId, ct)
            .ConfigureAwait(false);
        return reconciled.IsSuccess ? Result.Success : Result.Failure(reconciled.Error);
    }
}
