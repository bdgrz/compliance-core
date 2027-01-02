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

/// <summary>One explicitly approved, delivered, and revocable disclosure record.</summary>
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

    public long Revision => _current?.Revision ?? 0;

    public ArtifactDisclosureView? Current => _current;

    public ArtifactDisclosure(Uuid tenantId, Uuid disclosureId)
        : base(disclosureId, new EventStreamAddress(tenantId.ToString(), "artifact-disclosures",
            disclosureId.ToString()))
    {
        _tenantId = tenantId;
        On<ArtifactDisclosureApproved>(Apply);
        On<ArtifactDisclosureDelivered>(Apply);
        On<ArtifactDisclosureRevoked>(Apply);
    }

    public Result Approve(ArtifactDisclosureSourceSnapshot source, string recipient,
        string purpose, string rationale, ActorReference approvedBy, DateTimeOffset approvedAt)
    {
        var validInput = ValidActor(approvedBy) && approvedAt != default &&
                         Bounded(recipient, 1, MaximumRecipientLength) &&
                         Bounded(purpose, 1, MaximumTextLength) && Bounded(rationale, 1, MaximumTextLength);
        if (_current is { } existing)
        {
            // An exact retry resolves the original approval whatever later facts or source changes followed.
            if (!validInput)
                return Invalid("Disclosure approval requires a recipient, purpose, rationale, and personal approver.");
            return source?.Source == existing.Source && existing.Recipient == recipient.Trim() &&
                   existing.Purpose == purpose.Trim() && existing.Rationale == rationale.Trim() &&
                   existing.ApprovedBy == approvedBy && existing.ApprovedAt == approvedAt
                ? Result.Success
                : Conflict("A disclosure identity cannot be reused with changed approval intent.");
        }
        if (ValidateSource(source, requireAvailable: true) is { } sourceError)
            return Result.Failure(sourceError);
        if (!validInput)
            return Invalid("Disclosure approval requires a recipient, purpose, rationale, and personal approver.");
        recipient = recipient.Trim();
        purpose = purpose.Trim();
        rationale = rationale.Trim();

        var view = new ArtifactDisclosureView(_tenantId, Id, source.Source.SourceId,
            source.Source with { }, source.ContentLength, source.HandlingClass,
            source.HandlingPolicyRevision, source.Position, recipient, purpose, rationale,
            approvedBy, approvedAt, "approved", 1, null, null, null, null, false);
        RaiseEvent(new ArtifactDisclosureApproved(_tenantId, Id, 1, MemberId(approvedBy), view,
            approvedAt));
        return Result.Success;
    }

    public Result Deliver(ArtifactDisclosureSourceSnapshot source, long expectedRevision,
        string deliveryReference, ActorReference deliveredBy, DateTimeOffset deliveredAt)
    {
        if (_current is not { } current)
            return Missing();
        if (!ValidActor(deliveredBy) || deliveredAt == default ||
            !Bounded(deliveryReference, 1, MaximumRecipientLength))
            return Invalid("Disclosure delivery requires a bounded receipt reference and personal actor.");
        deliveryReference = deliveryReference.Trim();
        if (current.Delivery is { } existingDelivery)
            return source?.Source == current.Source && existingDelivery.DeliveryReference == deliveryReference &&
                   existingDelivery.DeliveredBy == deliveredBy && existingDelivery.DeliveredAt == deliveredAt
                ? Result.Success
                : Conflict("A disclosure delivery receipt is immutable.");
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
            return current.RevocationRationale == rationale && current.RevokedBy == revokedBy &&
                   current.RevokedAt == revokedAt && expectedRevision <= Revision
                ? Result.Success
                : Conflict("A disclosure revocation decision is immutable.");
        if (expectedRevision != Revision)
            return StaleRevision();
        if (current.Status is not ("approved" or "delivered"))
            return Conflict("Only an approved disclosure can be revoked.");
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

    void Apply(ArtifactDisclosureApproved ev) => _current = FreezeView(ev.State);

    void Apply(ArtifactDisclosureDelivered ev) => _current = FreezeView(ev.State);

    void Apply(ArtifactDisclosureRevoked ev) => _current = FreezeView(ev.State);

    RequestError? ValidateSource(ArtifactDisclosureSourceSnapshot source, bool requireAvailable)
    {
        if (source is null || source.Source is null || source.Source.TenantId != _tenantId ||
            source.Source.SourceKind != "evidence_artifact" || source.Source.SourceId == Uuid.Empty)
            return new(RequestErrorKind.NotFound, "The evidence artifact was not found in this tenant.");
        if (!ValidDigest(source.Source.ContentSha256) || source.Position == 0 ||
            source.ContentLength <= 0 || !HandlingClasses.Contains(source.HandlingClass) ||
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

    static Uuid? MemberId(ActorReference actor) => Uuid.TryParse(actor.Id, out var id) ? id : null;

    static bool ValidActor(ActorReference? actor) => actor is { Kind: "member", Display.Length: > 0 and <= 200 } &&
        Uuid.TryParse(actor.Id, out var memberId) && memberId != Uuid.Empty;

    static bool ValidDigest(string? value) => value is { Length: 64 } && value.All(static character =>
        character is >= '0' and <= '9' or >= 'a' and <= 'f');

    static bool Bounded(string? value, int minimum, int maximum) => value is not null &&
        value.Trim().Length >= minimum && value.Trim().Length <= maximum;

    static Result Missing() => Result.Failure(new RequestError(RequestErrorKind.NotFound,
        "The artifact disclosure was not found."));

    static Result Invalid(string message) => Result.Failure(new RequestError(RequestErrorKind.Validation, message));

    static Result Conflict(string message) => Result.Failure(new RequestError(RequestErrorKind.Conflict, message));

    Result StaleRevision() => Conflict($"The disclosure revision is {Revision}.");
}
