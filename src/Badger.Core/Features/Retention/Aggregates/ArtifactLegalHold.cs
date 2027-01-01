using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Retention.Projections;
using Badger.Features.Retention.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.Retention.Events;
using Badger.Features.Retention.Models;
namespace Badger.Features.Retention.Aggregates;

/// <summary>One indefinite legal hold and its one exact release, bound forever to the placed content.</summary>
public sealed class ArtifactLegalHold : Aggregate
{
    public const string Area = "artifact-legal-holds";
    readonly Uuid _tenantId;

    public ArtifactLegalHold(Uuid tenantId, Uuid holdId, Uuid selectedLogicalId = default)
        : base(holdId, new EventStreamAddress(tenantId.ToString(), Area, holdId.ToString()))
    {
        _tenantId = tenantId;
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<ArtifactLegalHoldPlaced>(Apply);
        On<ArtifactLegalHoldReleased>(Apply);
    }

    public NativeAcceptance Acceptance { get; }
    public ArtifactLegalHoldPlaced? Placement { get; private set; }
    public ArtifactLegalHoldReleased? Release { get; private set; }
    public long Revision => Release is not null ? 2 : Placement is not null ? 1 : 0;
    public ArtifactRetentionSource? Source => Placement?.Source;
    public ArtifactLegalHoldView? View => Placement is { } placed
        ? new(Id, placed.Reason, placed.RecordedBy, placed.RecordedAt,
            Release?.Reason, Release?.RecordedBy, Release?.RecordedAt)
        : null;

    public Result PreparePlace(ArtifactRetentionSourceSnapshot source, long expectedRevision, string reason)
    {
        if (!ValidSource(source) || expectedRevision < 0 || !ArtifactRetentionRules.ValidReason(reason))
            return ArtifactRetentionRules.Invalid("A legal hold requires exact durable content and a bounded reason.");
        return expectedRevision == 0 && Placement is null ? Result.Success :
            ArtifactRetentionRules.Conflict("The hold identity is already placed or its original revision changed.");
    }

    public Result PrepareRelease(ArtifactRetentionSourceSnapshot source, long expectedRevision, string reason,
        DateTimeOffset at)
    {
        if (!ValidSource(source) || expectedRevision < 0 || !ArtifactRetentionRules.ValidReason(reason) || at == default)
            return ArtifactRetentionRules.Invalid("A release requires exact durable content and a bounded reason.");
        if (Placement is null)
            return Result.Failure(new RequestError(RequestErrorKind.NotFound, "The legal hold was not found."));
        if (source.Source != Placement.Source || source.Position < Placement.SourcePosition)
            return ArtifactRetentionRules.Conflict("The release source differs from or precedes the exact held content.");
        if (Release is not null || expectedRevision != 1)
            return ArtifactRetentionRules.Conflict("The legal hold is released or its revision changed.");
        return at >= Placement.RecordedAt ? Result.Success :
            ArtifactRetentionRules.Invalid("A release cannot precede the placement.");
    }

    public Result Place(OperationProvenance operation, ArtifactRetentionSourceSnapshot source, string reason,
        ImmutableContentRef firstResponse, ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(firstResponse);
        ArgumentNullException.ThrowIfNull(operationResult);
        if (operation.LogicalId != Id || operation.LogicalId != Acceptance.SelectedLogicalId)
            return ArtifactRetentionRules.Invalid("The hold identity is its exact native creation operation.");
        if (ArtifactRetentionRules.Replay(Acceptance, operation) is { } retry)
            return retry;
        if (!ArtifactRetentionRules.ValidOperation(operation, Stream, "PlaceArtifactLegalHold", 0))
            return ArtifactRetentionRules.Invalid("The hold identity is its exact native creation operation.");
        var prepared = PreparePlace(source, 0, reason);
        if (!prepared.IsSuccess)
            return prepared;
        RaiseEvent(new ArtifactLegalHoldPlaced(source.Source, 1, source.Position, Id, reason.Trim(), operation.Actor,
            operation.AcceptedAt, operation, firstResponse, operationResult));
        return Result.Success;
    }

    public Result ReleaseHold(OperationProvenance operation, ArtifactRetentionSourceSnapshot source, string reason,
        ImmutableContentRef firstResponse, ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(firstResponse);
        ArgumentNullException.ThrowIfNull(operationResult);
        if (operation.LogicalId != Acceptance.SelectedLogicalId)
            return ArtifactRetentionRules.Invalid("A hold release is its exact native operation at the original revision.");
        if (ArtifactRetentionRules.Replay(Acceptance, operation) is { } retry)
            return retry;
        if (!ArtifactRetentionRules.ValidOperation(operation, Stream, "ReleaseArtifactLegalHold", 1))
            return ArtifactRetentionRules.Invalid("A hold release is its exact native operation at the original revision.");
        var prepared = PrepareRelease(source, 1, reason, operation.AcceptedAt);
        if (!prepared.IsSuccess)
            return prepared;
        RaiseEvent(new ArtifactLegalHoldReleased(source.Source, 2, source.Position, Id, reason.Trim(), operation.Actor,
            operation.AcceptedAt, operation, firstResponse, operationResult));
        return Result.Success;
    }

    bool ValidSource(ArtifactRetentionSourceSnapshot source) => Id != Uuid.Empty && _tenantId != Uuid.Empty &&
        ArtifactRetentionRules.ValidSource(source.Source) && source.Source.TenantId == _tenantId && source.Position > 0;

    void Apply(ArtifactLegalHoldPlaced ev)
    {

        Acceptance.Observe(ev);
        Placement = ev;
    }

    void Apply(ArtifactLegalHoldReleased ev)
    {

        Acceptance.Observe(ev);
        Release = ev;
    }

    bool ValidFact(OperationProvenance operation, ActorReference actor, DateTimeOffset at, string reason,
        string kind, long expected) => operation.Actor == actor && operation.AcceptedAt == at &&
        ArtifactRetentionRules.ValidReason(reason) && reason == reason.Trim() &&
        ArtifactRetentionRules.ValidOperation(operation, Stream, kind, expected);
}
