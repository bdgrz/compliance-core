using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.Retention.Commands;
using Badger.Features.Retention.Events;
using Badger.Features.Retention.Models;
namespace Badger.Features.Retention.Aggregates;

/// <summary>One engagement preservation hold with a report-issued-plus-one-year expiry.</summary>
public sealed class ArtifactEngagementHold : Aggregate
{
    const int MaximumTextLength = 2000;
    const int MaximumReferenceLength = 500;

    readonly Uuid _tenantId;
    ArtifactEngagementHoldView? _current;
    Uuid? _placedReportArtifactId;

    public long Revision => _current?.Revision ?? 0;

    public ArtifactEngagementHoldView? Current => _current;

    public ArtifactEngagementHold(Uuid tenantId, Uuid holdId)
        : base(holdId, new EventStreamAddress(tenantId.ToString(), "artifact-engagement-holds",
            holdId.ToString()))
    {
        _tenantId = tenantId;
        On<ArtifactEngagementHoldPlaced>(Apply);
        On<EngagementReportIssued>(Apply);
        On<ArtifactEngagementHoldReleased>(Apply);
    }

    public Result Place(Uuid engagementId, Uuid? reportArtifactId, string scope, string authority,
        string reason, ActorReference placedBy, DateTimeOffset placedAt)
    {
        scope = Clean(scope);
        authority = Clean(authority);
        reason = Clean(reason);
        if (_tenantId == Uuid.Empty || Id == Uuid.Empty || engagementId == Uuid.Empty ||
            reportArtifactId == Uuid.Empty || !ValidMember(placedBy) || placedAt == default ||
            !Bounded(scope, 1, MaximumTextLength) || !Bounded(authority, 1, MaximumTextLength) ||
            !Bounded(reason, 1, MaximumTextLength))
            return Invalid("An engagement hold needs valid scope, authority, reason, and personal attribution.");
        if (_current is { } current)
            return current.EngagementId == engagementId && _placedReportArtifactId == reportArtifactId &&
                   current.Scope == scope && current.Authority == authority && current.Reason == reason &&
                   SameMember(current.PlacedBy, placedBy)
                ? Result.Success
                : Conflict("An engagement hold identity cannot be reused with changed scope or authority.");

        var state = new ArtifactEngagementHoldView(_tenantId, Id, engagementId, reportArtifactId,
            scope, authority, reason, "active", 1, placedBy, placedAt, null, null, null, null,
            null, null, null, null, placedAt);
        RaiseEvent(new ArtifactEngagementHoldPlaced(_tenantId, Id, 1, MemberId(placedBy), state,
            placedAt));
        return Result.Success;
    }

    /// <summary>Records report issuance against the current revision (transitional overload for callers that carry no expected revision).</summary>
    public Result RecordReportIssued(Uuid engagementId, Uuid reportArtifactId,
        string issuerReference, ActorReference issuedBy, DateTimeOffset issuedAt) =>
        RecordReportIssued(Revision, engagementId, reportArtifactId, issuerReference, issuedBy, issuedAt);

    public Result RecordReportIssued(long expectedRevision, Uuid engagementId, Uuid reportArtifactId,
        string issuerReference, ActorReference issuedBy, DateTimeOffset issuedAt)
    {
        if (_current is not { } current)
            return Missing();
        issuerReference = Clean(issuerReference);
        if (engagementId != current.EngagementId || reportArtifactId == Uuid.Empty ||
            !ValidMember(issuedBy) || !Bounded(issuerReference, 1, MaximumReferenceLength) ||
            issuedAt < current.PlacedAt ||
            issuedAt == default || issuedAt.Year > 9992)
            return Invalid("Report issuance must match this held engagement with an exact artifact and reference.");
        if (current.ReportIssuedAt is not null)
            return current.ReportArtifactId == reportArtifactId &&
                   current.IssuerReference == issuerReference && SameMember(current.ReportIssuedBy, issuedBy) &&
                   current.ReportIssuedAt == issuedAt && expectedRevision <= Revision
                ? Result.Success
                : Conflict("An engagement hold can retain only one exact issued report identity.");
        if (current.ReportArtifactId is { } expected && expected != reportArtifactId)
            return Conflict("The issued report must match the artifact identity recorded by the hold.");
        if (current.Status == "released")
            return Conflict("A released engagement hold cannot be changed.");
        if (expectedRevision != Revision)
            return StaleRevision();

        var releaseEligibleOn = DateOnly.FromDateTime(issuedAt.UtcDateTime).AddYears(1);
        var state = current with
        {
            ReportArtifactId = reportArtifactId,
            IssuerReference = issuerReference,
            ReportIssuedBy = issuedBy,
            ReportIssuedAt = issuedAt,
            ReleaseEligibleOn = releaseEligibleOn,
            Revision = Revision + 1,
            UpdatedAt = issuedAt,
        };
        RaiseEvent(new EngagementReportIssued(_tenantId, Id, state.Revision,
            MemberId(issuedBy), state, issuedAt));
        return Result.Success;
    }

    public Result Release(long expectedRevision, string releaseAuthority, string rationale,
        ActorReference releasedBy, DateTimeOffset releasedAt)
    {
        if (_current is not { } current)
            return Missing();
        releaseAuthority = Clean(releaseAuthority);
        rationale = Clean(rationale);
        if (!ValidMember(releasedBy) || releasedAt == default ||
            !Bounded(releaseAuthority, 1, MaximumTextLength) ||
            !Bounded(rationale, 1, MaximumTextLength))
            return Invalid("Engagement hold release requires authority, rationale, and personal attribution.");
        if (current.Status == "released")
            return current.ReleaseAuthority == releaseAuthority && current.ReleaseRationale == rationale &&
                   SameMember(current.ReleasedBy, releasedBy) && expectedRevision == Revision - 1
                ? Result.Success
                : Conflict("An engagement hold release decision is immutable.");
        if (expectedRevision != Revision)
            return StaleRevision();
        if (current.ReleaseEligibleOn is not { } eligibleOn ||
            DateOnly.FromDateTime(releasedAt.UtcDateTime) < eligibleOn)
            return Conflict("An engagement hold remains active until one year after report issuance.");

        var state = current with
        {
            Status = "released",
            Revision = Revision + 1,
            ReleasedBy = releasedBy,
            ReleaseAuthority = releaseAuthority,
            ReleaseRationale = rationale,
            ReleasedAt = releasedAt,
            UpdatedAt = releasedAt,
        };
        RaiseEvent(new ArtifactEngagementHoldReleased(_tenantId, Id, state.Revision,
            MemberId(releasedBy), state, releasedAt));
        return Result.Success;
    }

    public bool IsActive(DateOnly asOf) => _current is { Status: "active" } current &&
        (current.ReleaseEligibleOn is not { } expiry || asOf < expiry);

    void Apply(ArtifactEngagementHoldPlaced ev)
    {
        _placedReportArtifactId = ev.State.ReportArtifactId;
        _current = ev.State with { };
    }

    void Apply(EngagementReportIssued ev) => _current = ev.State with { };

    void Apply(ArtifactEngagementHoldReleased ev) => _current = ev.State with { };

    static Uuid? MemberId(ActorReference actor) => Uuid.TryParse(actor.Id, out var id) ? id : null;

    static bool ValidMember(ActorReference? actor) => actor is { Kind: "member", Display.Length: > 0 and <= 200 } &&
        Uuid.TryParse(actor.Id, out var memberId) && memberId != Uuid.Empty;

    // A retry decides at a later time and may carry a new display name; only the member identifies who decided.
    static bool SameMember(ActorReference? first, ActorReference? second) =>
        first is not null && second is not null && first.Kind == second.Kind && first.Id == second.Id;

    static string Clean(string? text) => (text ?? string.Empty).Trim();

    static bool Bounded(string? text, int minimum, int maximum) => text is not null &&
        text.Trim().Length >= minimum && text.Trim().Length <= maximum;

    static Result Missing() => Result.Failure(new RequestError(RequestErrorKind.NotFound,
        "The artifact engagement hold was not found."));

    static Result Invalid(string reason) => Result.Failure(new RequestError(RequestErrorKind.Validation, reason));

    static Result Conflict(string reason) => Result.Failure(new RequestError(RequestErrorKind.Conflict, reason));

    Result StaleRevision() => Conflict($"The engagement hold revision is {Revision}.");
}
