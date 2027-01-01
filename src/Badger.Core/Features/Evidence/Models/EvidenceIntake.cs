using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Artifacts.Contracts;
using Badger.Features.Artifacts.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Rules;
using Badger.Features.Evidence.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Handlers;
namespace Badger.Features.Evidence.Models;

/// <summary>
///     Captures uploaded content as evidence under M0-D16: store by digest, register as pending inspection, then apply
///     the inspection result durably before its storage effect. Request retries resume pending inspection or the
///     recorded verdict's storage effect. Malware is quarantined; a detected secret or invalid upload is purged.
///     Identical content in a tenant resolves to one artifact, preserving its initial metadata and collector.
/// </summary>
public sealed class EvidenceIntake(IArtifactContentStore store, IArtifactInspector inspector,
    IAggregateReader reader, IAggregateWriter writer, TimeProvider clock)
{
    public async ValueTask<Result<EvidenceCapture>> CaptureAsync(Uuid tenantId, Stream content,
        EvidenceArtifactContent metadata, ActorReference collector, RequestDispatchContext dispatch,
        CancellationToken ct)
    {
        var normalized = EvidenceRules.Normalize(metadata);
        if (EvidenceRules.ValidateMetadata(normalized) is { } invalid)
            return Validation(invalid);
        ArtifactContentWrite written;
        try
        {
            written = await store.StoreIfAbsentAsync(tenantId, content, ct).ConfigureAwait(false);
        }
        catch (ArgumentOutOfRangeException)
        {
            return Validation($"Evidence content may not exceed the maximum artifact size.");
        }
        var reference = written.Content;
        if (reference.Length <= 0)
        {
            var cleanup = await store.DeleteAsync(reference, ct).ConfigureAwait(false);
            return cleanup == ArtifactDeletionResult.Held
                ? Conflict("Empty evidence content could not be removed because a storage hold is active.")
                : Validation("Evidence content must contain at least one byte.");
        }

        var artifact = await reader.HydrateAsync(new EvidenceArtifact(tenantId, IdFor(tenantId, reference.Sha256)),
            ct).ConfigureAwait(false);
        var duplicate = artifact.IsCreated;
        if (!duplicate)
        {
            var registered = artifact.Register(normalized, reference.Sha256, reference.Length, collector,
                clock.GetUtcNow());
            if (!registered.IsSuccess)
                return Result<EvidenceCapture>.Failure(registered.Error);
            await writer.SaveAsync(artifact, dispatch, ct).ConfigureAwait(false);
        }
        if (artifact.State == EvidenceArtifactStates.PendingInspection)
        {
            var inspection = await inspector.InspectAsync(reference, ct).ConfigureAwait(false);
            var outcome = inspection.State switch
            {
                ArtifactInspectionState.Clean => EvidenceInspectionOutcome.Clean,
                ArtifactInspectionState.Quarantined => EvidenceInspectionOutcome.Malware,
                ArtifactInspectionState.SecretDetected => EvidenceInspectionOutcome.SecretDetected,
                ArtifactInspectionState.Invalid => EvidenceInspectionOutcome.Invalid,
                _ => (EvidenceInspectionOutcome?)null,
            };
            if (outcome is { } result)
            {
                if (artifact.RecordInspection(result, clock.GetUtcNow()) is { } failure)
                    return Conflict(failure.Message ?? "The evidence artifact could not record its inspection.");
                await writer.SaveAsync(artifact, dispatch, ct).ConfigureAwait(false);
            }
        }
        var reconciled = await new EvidenceArtifactStorageReconciler(store, reader)
            .ReconcileAsync(tenantId, artifact.Id, ct).ConfigureAwait(false);
        if (!reconciled.IsSuccess)
            return Result<EvidenceCapture>.Failure(reconciled.Error);
        var current = reconciled.Value;
        return Result<EvidenceCapture>.Success(new EvidenceCapture(current.Id, current.State!,
            current.StateReason, duplicate));
    }

    public static Uuid IdFor(Uuid tenantId, string sha256) =>
        Uuid.CreateVersion5(tenantId, "evidence-content:" + sha256);

    static Result<EvidenceCapture> Conflict(string message) =>
        Result<EvidenceCapture>.Failure(new RequestError(RequestErrorKind.Conflict, message));

    static Result<EvidenceCapture> Validation(string message) =>
        Result<EvidenceCapture>.Failure(new RequestError(RequestErrorKind.Validation, message));
}
