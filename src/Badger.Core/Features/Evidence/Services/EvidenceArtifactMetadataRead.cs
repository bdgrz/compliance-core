using System.Security.Cryptography;
using System.Text.Json;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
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
using Badger.Features.Evidence.Projections;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Evidence.Events;
using Badger.Features.Processes.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Evidence.Services;

/// <summary>Captures existing canonical metadata without opening, disclosing or copying content.</summary>
sealed class EvidenceArtifactMetadataRead(IAggregateReader reader, IDomainEventReader events)
{
    public async ValueTask<Result<EvidenceArtifactMetadataView>> GetAsync(Uuid tenantId, Uuid artifactId, CancellationToken ct)
    {
        var captured = await GetCapturedAsync(tenantId, artifactId, ct).ConfigureAwait(false);
        return captured.IsSuccess ? Result<EvidenceArtifactMetadataView>.Success(captured.Value.Metadata) :
            Result<EvidenceArtifactMetadataView>.Failure(captured.Error);
    }

    public ValueTask<Result<EvidenceArtifactMetadataSnapshot>> GetCapturedAsync(Uuid tenantId, Uuid artifactId, CancellationToken ct) =>
        CaptureAsync(reader, events, tenantId, artifactId, ct);

    internal static async ValueTask<Result<EvidenceArtifactMetadataSnapshot>> CaptureAsync(IAggregateReader reader,
        IDomainEventReader events, Uuid tenantId, Uuid artifactId, CancellationToken ct)
    {
        EvidenceArtifact artifact;
        try
        {
            artifact = await reader.HydrateAsync(new EvidenceArtifact(tenantId, artifactId), ct)
                .ConfigureAwait(false);
        }
        catch (InvalidOperationException exception) when (IsInvalidEvidenceHistory(exception))
        {
            return Missing();
        }
        if (artifact.Registration is not { } registration || registration.TenantId != tenantId ||
            registration.ArtifactId != artifactId || registration.Metadata.EventId == Uuid.Empty ||
            registration.Metadata.AggregateId != artifactId ||
            registration.Content is not { Title: not null, EvidenceType: not null, Source: not null, HandlingClass: not null } ||
            registration.Collector is null ||
            EvidenceRules.Validate(registration.Content, registration.ContentSha256, registration.ContentLength) is not null)
            return Missing();
        var position = artifact.CommittedStreamPosition;
        ulong expectedOffset = 0;
        var currentContent = registration.Content;
        string? state = null;
        string? reason = null;
        DateTimeOffset? availabilityRecordedAt = null;
        await foreach (var source in events.ReadAsync(artifact.Stream, 0, ct).WithCancellation(ct).ConfigureAwait(false))
        {
            if (source.Stream != artifact.Stream || source.ResourceOffset != expectedOffset || source.ResourceOffset >= position)
                return Changed();
            if (source.Event.Metadata.EventId == Uuid.Empty || source.Event.Metadata.AggregateId != artifactId)
                return Missing();
            expectedOffset++;
            switch (source.Event)
            {
                case EvidenceArtifactRegistered ev when ev.TenantId == tenantId && ev.ArtifactId == artifactId &&
                                                        state is null && ev == registration &&
                                                        ev.Metadata.EventId == registration.Metadata.EventId:
                    state = EvidenceArtifactStates.PendingInspection;
                    break;
                case EvidenceArtifactInspected ev when ev.TenantId == tenantId && ev.ArtifactId == artifactId &&
                                                       state == EvidenceArtifactStates.PendingInspection && ValidInspection(ev):
                    state = ev.State;
                    reason = ev.Reason;
                    if (ev.State == EvidenceArtifactStates.Available)
                        availabilityRecordedAt = ev.InspectedAt;
                    break;
                case EvidenceArtifactQuarantineReleased ev when ev.TenantId == tenantId && ev.ArtifactId == artifactId &&
                                                                state == EvidenceArtifactStates.Quarantined && reason == EvidenceArtifactStates.Malware &&
                                                                ev.Revision == (long)expectedOffset && ev.RequestId != Uuid.Empty &&
                                                                ev.RescanState == "clean" && ev.RescannedAt != default &&
                                                                ev.RescannedAt <= ev.DecidedAt && ev.DecidedAt != default &&
                                                                !string.IsNullOrWhiteSpace(ev.Rationale) && ev.Rationale.Length <= EvidenceRules.MaximumTextLength &&
                                                                ev.DecidedBy is { Kind: "member", Id.Length: > 0, Display.Length: > 0 }:
                    state = EvidenceArtifactStates.Available;
                    reason = null;
                    availabilityRecordedAt = ev.DecidedAt;
                    break;
                case ArtifactHandlingClassChanged ev when ev.TenantId == tenantId && ev.ArtifactId == artifactId &&
                    ev.Revision == (long)expectedOffset && state is not (null or EvidenceArtifactStates.Rejected or EvidenceArtifactStates.Disposed) &&
                    ev.PreviousClass == currentContent.HandlingClass && ev.HandlingClass != ev.PreviousClass &&
                    ev.HandlingClass is "public" or "internal" or "confidential" or "restricted" &&
                    !string.IsNullOrWhiteSpace(ev.Rationale) && ev.Rationale.Trim() == ev.Rationale &&
                    ev.Rationale.Length <= EvidenceRules.MaximumTextLength:
                    currentContent = currentContent with { HandlingClass = ev.HandlingClass };
                    break;
                case EvidenceArtifactDownloadIssued ev when ev.TenantId == tenantId && ev.ArtifactId == artifactId &&
                                                           state == EvidenceArtifactStates.Available && reason is null &&
                                                           ev.Revision == (long)expectedOffset && ev.RequestId != Uuid.Empty &&
                                                           ev.ContentSha256 == registration.ContentSha256 &&
                                                           ev.ContentLength == registration.ContentLength &&
                                                           !string.IsNullOrWhiteSpace(ev.Purpose) &&
                                                           ev.Purpose.Trim() == ev.Purpose &&
                                                           ev.Purpose.Length <= EvidenceRules.MaximumTextLength &&
                                                           ev.IssuedBy is
                                                           {
                                                               Kind: "member", Id.Length: > 0,
                                                               Display.Length: > 0 and <= 200
                                                           } &&
                                                           ev.IssuedAt >= registration.RegisteredAt &&
                                                           ev.IssuedAt != default:
                    break;
                default:
                    return Missing();
            }
        }
        if (expectedOffset != position)
            return Changed();
        if (state != artifact.State || reason != artifact.StateReason || currentContent != artifact.Content)
            return Missing();
        var view = new EvidenceArtifactMetadataView(tenantId, artifactId, position,
            registration.ContentSha256, registration.ContentLength,
            state is EvidenceArtifactStates.Rejected or EvidenceArtifactStates.Disposed ? null : currentContent,
            registration.Collector, registration.RegisteredAt, state!, reason);
        var current = await reader.HydrateAsync(new EvidenceArtifact(tenantId, artifactId), ct).ConfigureAwait(false);
        if (current.CommittedStreamPosition != position)
            return Changed();
        var digest = Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(registration,
            ComplianceCoreJsonContext.Default.EvidenceArtifactRegistered)));
        return Result<EvidenceArtifactMetadataSnapshot>.Success(new(view, registration.Metadata.EventId, digest, availabilityRecordedAt));
    }

    public async ValueTask<Result> CheckAsync(EvidenceArtifactMetadataView original, CancellationToken ct)
    {
        var current = await reader.HydrateAsync(new EvidenceArtifact(original.TenantId, original.ArtifactId), ct).ConfigureAwait(false);
        return current.CommittedStreamPosition == original.SourcePosition ? Result.Success : Result.Failure(
            new RequestError(RequestErrorKind.Conflict, "Artifact metadata changed during this request.", isTransient: true));
    }

    static bool ValidInspection(EvidenceArtifactInspected ev) => ev.State switch
    {
        EvidenceArtifactStates.Available => ev.Reason is null,
        EvidenceArtifactStates.Quarantined => ev.Reason == EvidenceArtifactStates.Malware,
        EvidenceArtifactStates.Rejected => ev.Reason is EvidenceArtifactStates.SecretDetected or EvidenceArtifactStates.Invalid,
        _ => false
    };

    static bool IsInvalidEvidenceHistory(InvalidOperationException exception) => exception.Message is
        "The evidence artifact registration event is invalid." or
        "The evidence artifact inspection event is invalid." or
        "The evidence quarantine release event is invalid." or
        "The evidence handling class change event is invalid.";

    static Result<EvidenceArtifactMetadataSnapshot> Missing() => Result<EvidenceArtifactMetadataSnapshot>.Failure(
        new RequestError(RequestErrorKind.NotFound, "The artifact metadata was not found."));
    static Result<EvidenceArtifactMetadataSnapshot> Changed() => Result<EvidenceArtifactMetadataSnapshot>.Failure(
        new RequestError(RequestErrorKind.Conflict, "Artifact metadata changed during this request.", isTransient: true));
}
