using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.Artifacts.Contracts;
using Badger.Features.Artifacts.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Evidence.Services;

/// <summary>
///     Finishes a durable inspection verdict using the current canonical registration. Source,
///     content and checkpoints are separate resources; a later source transition can race an effect.
/// </summary>
public sealed class EvidenceArtifactStorageReconciler(IArtifactContentStore store, IAggregateReader reader)
{
    public async ValueTask<Result<EvidenceArtifact>> ReconcileAsync(Uuid tenantId, Uuid artifactId,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var artifact = await reader.HydrateAsync(new EvidenceArtifact(tenantId, artifactId), ct)
            .ConfigureAwait(false);
        var registration = artifact.Registration;
        if (tenantId == Uuid.Empty || artifactId == Uuid.Empty || registration is null ||
            registration.TenantId != tenantId || registration.ArtifactId != artifactId ||
            registration.Content is null ||
            EvidenceRules.Validate(registration.Content, registration.ContentSha256, registration.ContentLength) is not null)
            return Failure("The evidence artifact has no valid canonical content registration.");
        var reference = new ArtifactContentReference(registration.TenantId,
            registration.ContentSha256, registration.ContentLength);
        ct.ThrowIfCancellationRequested();
        switch (artifact.State)
        {
            case EvidenceArtifactStates.Quarantined when artifact.StateReason == EvidenceArtifactStates.Malware:
                if (!await store.QuarantineAsync(reference, ct).ConfigureAwait(false))
                {
                    await using var verified = await store.OpenQuarantinedAsync(reference, ct).ConfigureAwait(false);
                    if (verified is null)
                        return Failure("The evidence content could not be quarantined.");
                }
                break;
            case EvidenceArtifactStates.Rejected when artifact.StateReason is
                EvidenceArtifactStates.SecretDetected or EvidenceArtifactStates.Invalid:
                if (await store.DeleteAsync(reference, ct).ConfigureAwait(false) is not
                    (ArtifactDeletionResult.Deleted or ArtifactDeletionResult.NotFound))
                    return Failure("The rejected evidence content could not be purged.");
                break;
            case EvidenceArtifactStates.PendingInspection:
            case EvidenceArtifactStates.Disposed:
                break;
            case EvidenceArtifactStates.Available when artifact.QuarantineReleaseRequestId is not null:
                if (!await store.ReleaseQuarantineAsync(reference, ct).ConfigureAwait(false))
                {
                    await using var verified = await store.OpenVerifiedAsync(reference, ct)
                        .ConfigureAwait(false);
                    if (verified is null)
                        return Failure("The cleanly rescanned evidence content could not be released from quarantine.");
                }
                break;
            case EvidenceArtifactStates.Available:
                break;
            default:
                return Failure("The evidence artifact has an unrecognized inspection state or reason.");
        }
        ct.ThrowIfCancellationRequested();
        return Result<EvidenceArtifact>.Success(artifact);
    }

    static Result<EvidenceArtifact> Failure(string message) =>
        Result<EvidenceArtifact>.Failure(new RequestError(RequestErrorKind.Conflict, message));
}
