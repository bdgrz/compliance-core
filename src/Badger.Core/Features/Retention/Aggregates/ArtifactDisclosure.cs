using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Projections;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Commands;
using Badger.Features.Retention.Events;
using Badger.Features.Retention.Models;
using Badger.Features.Retention.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Cntryl.Portia;
namespace Badger.Features.Retention.Aggregates;

/// <summary>
///     One disclosure of one artifact: requested by its approver, approved or refused by the artifact owner's
///     decision, then delivered and revocable.
/// </summary>
public sealed class ArtifactDisclosure : Aggregate
{
    const int MaximumTextLength = 2000;
    const int MaximumRecipientLength = 500;
    static readonly HashSet<string> HandlingClasses =
    [
with(StringComparer.Ordinal),         "public", "internal", "confidential", "restricted"
    ];

    readonly Uuid _tenantId;
    ArtifactDisclosureView? _current;
    long? _requestedArtifactRevision;

    public long Revision => _current?.Revision ?? 0;

    public ArtifactDisclosureView? Current => _current;

    public ArtifactDisclosure(Uuid tenantId, Uuid disclosureId)
        : base(disclosureId, new EventStreamAddress(tenantId.ToString(), "artifact-disclosures",
            disclosureId.ToString()))
    {
        _tenantId = tenantId;
        On<ArtifactDisclosureRequested>(Apply);
        On<ArtifactDisclosureRefused>(Apply);
        On<ArtifactDisclosureApproved>(Apply);
        On<ArtifactDisclosureDelivered>(Apply);
        On<ArtifactDisclosureRevoked>(Apply);
    }

    /// <summary>Records the approver's decision; it takes effect only when the artifact owner releases the content.</summary>
    public Result Request(ArtifactDisclosureSourceSnapshot source, string recipient,
        string purpose, string rationale, ActorReference approvedBy, DateTimeOffset requestedAt)
    {
        if (_current is not null)
            return ConfirmRequest(source?.Source?.SourceId ?? Uuid.Empty, source?.ArtifactRevision ?? 0, recipient,
                purpose, rationale, approvedBy);
        if (ValidateSource(source, requireAvailable: true) is { } sourceError)
            return Result.Failure(sourceError);
        if (!ValidRequest(recipient, purpose, rationale, approvedBy) || requestedAt == default)
            return InvalidRequest();

        var view = new ArtifactDisclosureView(_tenantId, Id, source.Source.SourceId,
            source.Source with { }, source.ContentLength, source.HandlingClass,
            source.HandlingPolicyRevision, source.Position, recipient.Trim(), purpose.Trim(), rationale.Trim(),
            approvedBy, requestedAt, "requested", 1, null, null, null, null, false);
        RaiseEvent(new ArtifactDisclosureRequested(_tenantId, Id, 1, MemberId(approvedBy), view,
            requestedAt, source.ArtifactRevision));
        return Result.Success;
    }

    /// <summary>Confirms an exact retry of the original request, whatever later facts or source changes followed.</summary>
    public Result ConfirmRequest(Uuid artifactId, long artifactRevision, string recipient, string purpose,
        string rationale, ActorReference approvedBy)
    {
        if (_current is not { } existing)
            return Missing();
        if (!ValidRequest(recipient, purpose, rationale, approvedBy))
            return InvalidRequest();
        return existing.ArtifactId == artifactId && _requestedArtifactRevision == artifactRevision &&
               existing.Recipient == recipient.Trim() && existing.Purpose == purpose.Trim() &&
               existing.Rationale == rationale.Trim() && SameMember(existing.ApprovedBy, approvedBy)
            ? Result.Success
            : Conflict("A disclosure identity cannot be reused with changed approval intent.");
    }

    /// <summary>The artifact owner released its content, so the disclosure is approved and may be delivered.</summary>
    public Result ConfirmRelease(DateTimeOffset releasedAt)
    {
        if (_current is not { } current)
            return Missing();
        if (current.Status == "refused")
            return Conflict("The artifact owner already refused this disclosure.");
        // A repeat of the release, or a revocation that came first, leaves nothing to record.
        if (current.Status != "requested")
            return Result.Success;
        var approved = current with { Status = "approved", Revision = Revision + 1, ApprovedAt = releasedAt };
        RaiseEvent(new ArtifactDisclosureApproved(_tenantId, Id, approved.Revision,
            MemberId(current.ApprovedBy), approved, releasedAt));
        return Result.Success;
    }

    /// <summary>The artifact owner refused, which ends the disclosure.</summary>
    public Result RecordRefusal(string? reason, DateTimeOffset refusedAt)
    {
        if (_current is not { } current)
            return Missing();
        if (current.Status is "refused" or "revoked")
            return Result.Success;
        if (current.Status != "requested")
            return Conflict("The artifact owner already released this disclosure.");
        if (!Bounded(reason, 1, MaximumTextLength))
            return Invalid("A disclosure refusal requires a bounded reason.");
        var refused = current with { Status = "refused", Revision = Revision + 1 };
        RaiseEvent(new ArtifactDisclosureRefused(_tenantId, Id, refused.Revision,
            MemberId(current.ApprovedBy), refused, refusedAt, reason!.Trim()));
        return Result.Success;
    }

    public Result Deliver(ArtifactDisclosureSourceSnapshot source, long expectedRevision,
        string deliveryReference, ActorReference deliveredBy, DateTimeOffset deliveredAt)
    {
        if (_current is not { } current)
            return Missing();
        if (current.Delivery is not null)
            return ConfirmDelivery(deliveryReference, deliveredBy, deliveredAt);
        if (!ValidDelivery(deliveryReference, deliveredBy, deliveredAt))
            return InvalidDelivery();
        deliveryReference = deliveryReference.Trim();
        if (expectedRevision != Revision)
            return StaleRevision();
        if (current.Status != "approved")
            return Conflict("Only an approved disclosure can be delivered.");
        if (deliveredAt < current.ApprovedAt)
            return Invalid("A disclosure cannot be delivered before it was approved.");
        if (ValidateSource(source, requireAvailable: true) is { } sourceError)
            return Result.Failure(sourceError);
        if (!SameSource(current, source))
            return Conflict("The artifact content or handling policy changed after disclosure approval.");

        var delivered = current with
        {
            Status = "delivered",
            Revision = Revision + 1,
            Delivery = new ArtifactDisclosureDeliveryView(deliveryReference, deliveredBy,
                deliveredAt, source.Position),
            DownloadedCopiesRecallable = false,
        };
        RaiseEvent(new ArtifactDisclosureDelivered(_tenantId, Id, delivered.Revision,
            MemberId(deliveredBy), delivered, deliveredAt));
        return Result.Success;
    }

    /// <summary>Confirms an exact retry of the recorded delivery receipt, whatever happened to the artifact since.</summary>
    public Result ConfirmDelivery(string deliveryReference, ActorReference deliveredBy, DateTimeOffset deliveredAt)
    {
        if (_current?.Delivery is not { } delivery)
            return Missing();
        if (!ValidDelivery(deliveryReference, deliveredBy, deliveredAt))
            return InvalidDelivery();
        return delivery.DeliveryReference == deliveryReference.Trim() &&
               SameMember(delivery.DeliveredBy, deliveredBy) && delivery.DeliveredAt == deliveredAt
            ? Result.Success
            : Conflict("A disclosure delivery receipt is immutable.");
    }

    public Result Revoke(long expectedRevision, string rationale, ActorReference revokedBy,
        DateTimeOffset revokedAt)
    {
        if (_current is not { } current)
            return Missing();
        if (!ValidActor(revokedBy) || revokedAt == default ||
            !Bounded(rationale, 1, MaximumTextLength))
            return Invalid("Disclosure revocation requires a bounded rationale and personal actor.");
        rationale = rationale.Trim();
        if (current.Status == "revoked")
            return current.RevocationRationale == rationale && SameMember(current.RevokedBy, revokedBy) &&
                   expectedRevision == Revision - 1
                ? Result.Success
                : Conflict("A disclosure revocation decision is immutable.");
        if (expectedRevision != Revision)
            return StaleRevision();
        if (current.Status is not ("requested" or "approved" or "delivered"))
            return Conflict("Only a requested or approved disclosure can be revoked.");
        if (revokedAt < current.ApprovedAt)
            return Invalid("A disclosure cannot be revoked before it was approved.");

        var revoked = current with
        {
            Status = "revoked",
            Revision = Revision + 1,
            RevokedBy = revokedBy,
            RevocationRationale = rationale,
            RevokedAt = revokedAt,
            DownloadedCopiesRecallable = false,
        };
        RaiseEvent(new ArtifactDisclosureRevoked(_tenantId, Id, revoked.Revision,
            MemberId(revokedBy), revoked, revokedAt));
        return Result.Success;
    }

    void Apply(ArtifactDisclosureRequested ev)
    {
        _current = FreezeView(ev.State);
        _requestedArtifactRevision = ev.ArtifactRevision;
    }

    void Apply(ArtifactDisclosureRefused ev) => _current = FreezeView(ev.State);

    void Apply(ArtifactDisclosureApproved ev) => _current = FreezeView(ev.State);

    void Apply(ArtifactDisclosureDelivered ev) => _current = FreezeView(ev.State);

    void Apply(ArtifactDisclosureRevoked ev) => _current = FreezeView(ev.State);

    RequestError? ValidateSource(ArtifactDisclosureSourceSnapshot source, bool requireAvailable)
    {
        if (source is null || source.Source is null || source.Source.TenantId != _tenantId ||
            source.Source.SourceKind != "evidence_artifact" || source.Source.SourceId == Uuid.Empty)
            return new(RequestErrorKind.NotFound, "The evidence artifact was not found in this tenant.");
        if (!ValidDigest(source.Source.ContentSha256) || source.Position == 0 ||
            source.ArtifactRevision <= 0 || source.ContentLength <= 0 || !HandlingClasses.Contains(source.HandlingClass) ||
            source.HandlingPolicyRevision <= 0 || source.ArtifactState is not ("available" or "quarantined" or
                "pending_inspection" or "rejected" or "disposed"))
            return new(RequestErrorKind.Conflict, "The evidence identity or handling policy is not current.");
        if (requireAvailable && source.ArtifactState != "available")
            return new(RequestErrorKind.Conflict,
                "Only available, inspected evidence can be disclosed.");
        return null;
    }

    static bool SameSource(ArtifactDisclosureView view, ArtifactDisclosureSourceSnapshot source) =>
        view.Source == source.Source && view.ContentLength == source.ContentLength &&
        view.HandlingClass == source.HandlingClass &&
        view.HandlingPolicyRevision == source.HandlingPolicyRevision &&
        source.Position >= view.ApprovedSourcePosition;

    static ArtifactDisclosureView FreezeView(ArtifactDisclosureView state) => state with
    {
        Source = state.Source with { },
    };

    static bool ValidRequest(string? recipient, string? purpose, string? rationale, ActorReference? approvedBy) =>
        ValidActor(approvedBy) && Bounded(recipient, 1, MaximumRecipientLength) &&
        Bounded(purpose, 1, MaximumTextLength) && Bounded(rationale, 1, MaximumTextLength);

    static bool ValidDelivery(string? deliveryReference, ActorReference? deliveredBy, DateTimeOffset deliveredAt) =>
        ValidActor(deliveredBy) && deliveredAt != default && Bounded(deliveryReference, 1, MaximumRecipientLength);

    // A display name can change between attempts; only the member identifies who decided.
    static bool SameMember(ActorReference? first, ActorReference? second) =>
        first is not null && second is not null && first.Kind == second.Kind && first.Id == second.Id;

    static Uuid? MemberId(ActorReference actor) => Uuid.TryParse(actor.Id, out var id) ? id : null;

    static bool ValidActor(ActorReference? actor) => actor is { Kind: "member", Display.Length: > 0 and <= 200 } &&
        Uuid.TryParse(actor.Id, out var memberId) && memberId != Uuid.Empty;

    static bool ValidDigest(string? value) => value is { Length: 64 } && value.All(static character =>
        character is >= '0' and <= '9' or >= 'a' and <= 'f');

    static bool Bounded(string? value, int minimum, int maximum) => value is not null &&
        value.Trim().Length >= minimum && value.Trim().Length <= maximum;

    static Result Missing() => Result.Failure(new RequestError(RequestErrorKind.NotFound,
        "The artifact disclosure was not found."));

    static Result InvalidRequest() =>
        Invalid("Disclosure approval requires a recipient, purpose, rationale, and personal approver.");

    static Result InvalidDelivery() =>
        Invalid("Disclosure delivery requires a bounded receipt reference and personal actor.");

    static Result Invalid(string message) => Result.Failure(new RequestError(RequestErrorKind.Validation, message));

    static Result Conflict(string message) => Result.Failure(new RequestError(RequestErrorKind.Conflict, message));

    Result StaleRevision() => Conflict($"The disclosure revision is {Revision}.");
}
