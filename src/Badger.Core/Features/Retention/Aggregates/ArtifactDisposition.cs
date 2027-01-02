using System.Collections.ObjectModel;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Policies.Aggregates;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Projections;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Commands;
using Badger.Features.Retention.Events;
using Badger.Features.Retention.Models;
using Badger.Features.Retention.Projections;
using Badger.Features.Retention.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Cntryl.Portia;
namespace Badger.Features.Retention.Aggregates;

/// <summary>One approved disposal intent and its durable, retryable storage execution history.</summary>
public sealed class ArtifactDisposition : Aggregate
{
    const int MaximumAttempts = 16;
    const int MaximumRationaleLength = 2000;
    const int MaximumFailureCodeLength = 128;
    static readonly HashSet<string> RetentionPolicies =
    [
with(StringComparer.Ordinal),         ArtifactRetentionRules.Policy
    ];
    static readonly HashSet<string> HandlingClasses =
    [
with(StringComparer.Ordinal),         "public", "internal", "confidential", "restricted"
    ];

    readonly Uuid _tenantId;
    ArtifactDispositionView? _current;

    public long Revision => _current?.Revision ?? 0;

    public ArtifactDispositionView? Current => _current;

    public ArtifactDisposition(Uuid tenantId, Uuid dispositionId)
        : base(dispositionId, new EventStreamAddress(tenantId.ToString(), "artifact-dispositions",
            dispositionId.ToString()))
    {
        _tenantId = tenantId;
        On<ArtifactDispositionApproved>(Apply);
        On<ArtifactDispositionExecutionRequested>(Apply);
        On<ArtifactDispositionResultRecorded>(Apply);
    }

    public Result Approve(ArtifactDispositionEligibilitySnapshot eligibility, long expectedRevision,
        string rationale, ActorReference approvedBy, DateTimeOffset approvedAt)
    {
        if (eligibility?.Source?.TenantId != _tenantId)
            return Result.Failure(new RequestError(RequestErrorKind.NotFound,
                "The artifact disposition source was not found in this tenant."));
        if (ValidateEligibility(eligibility) is { } eligibilityError)
            return Result.Failure(eligibilityError);
        if (!ValidMember(approvedBy) || approvedAt == default ||
            !Bounded(rationale, 1, MaximumRationaleLength))
            return Invalid("Disposition approval requires an Org Admin actor and a bounded rationale.");
        rationale = rationale.Trim();
        if (_current is { } existing)
            return SameEligibility(existing, eligibility) && existing.Rationale == rationale &&
                   existing.ApprovedBy == approvedBy && existing.ApprovedAt == approvedAt &&
                   expectedRevision <= Revision
                ? Result.Success
                : Conflict("A disposition identity cannot be reused with changed source or approval intent.");
        if (expectedRevision != 0)
            return StaleRevision();

        var state = FromEligibility(eligibility, Id, rationale, approvedBy, approvedAt);
        RaiseEvent(new ArtifactDispositionApproved(_tenantId, Id, 1, MemberId(approvedBy), state,
            approvedAt));
        return Result.Success;
    }

    public Result RequestExecution(long expectedRevision,
        ArtifactDispositionEligibilitySnapshot eligibility, ActorReference requestedBy,
        DateTimeOffset requestedAt)
    {
        if (_current is not { } current)
            return Missing();
        if (eligibility?.Source?.TenantId != _tenantId)
            return Result.Failure(new RequestError(RequestErrorKind.NotFound,
                "The artifact disposition source was not found in this tenant."));
        if (!ValidActor(requestedBy) || requestedAt == default)
            return Invalid("Disposition execution requires an attributed member or system process.");
        if (current.Status == "executing" && current.Attempts.Count > 0 &&
            current.Attempts[^1] is { Status: "requested" } retry &&
            retry.RequestedBy == requestedBy && retry.RequestedAt == requestedAt &&
            SameEligibility(current, eligibility))
            return Result.Success;
        if (expectedRevision < Revision && current.Attempts.Any(attempt =>
                attempt.RequestedBy == requestedBy && attempt.RequestedAt == requestedAt &&
                attempt.SourcePosition == eligibility.Position))
            return Result.Success;
        if (expectedRevision != Revision)
            return StaleRevision();
        if (current.Status is not ("approved" or "failed"))
            return Conflict("Only an approved or failed disposition may be executed or retried.");
        if (ValidateEligibility(eligibility) is { } eligibilityError)
            return Result.Failure(eligibilityError);
        if (!SameEligibility(current, eligibility))
            return Conflict("A hold, reliance, retention, or artifact change blocks disposition execution.");
        if (current.Attempts.Count >= MaximumAttempts)
            return Conflict("The disposition reached its execution-attempt limit.");

        var attempt = new ArtifactDispositionAttemptView(current.Attempts.Count + 1, "requested",
            requestedBy, requestedAt, eligibility.Position, null, null, null, null);
        var next = current with
        {
            Status = "executing",
            Revision = Revision + 1,
            SourcePosition = eligibility.Position,
            ActiveHoldIds = FreezeIds(eligibility.ActiveHoldIds),
            HistoricalRelianceIds = FreezeIds(eligibility.HistoricalRelianceIds),
            ApprovedAsOf = eligibility.AsOf,
            Attempts = Append(current.Attempts, attempt),
            UpdatedAt = requestedAt,
        };
        RaiseEvent(new ArtifactDispositionExecutionRequested(_tenantId, Id, next.Revision,
            MemberId(requestedBy), next, requestedAt));
        return Result.Success;
    }

    public Result RecordExecutionResult(long expectedRevision, string outcome, string? failureCode,
        ActorReference completedBy, DateTimeOffset completedAt)
    {
        if (_current is not { } current)
            return Missing();
        if (!ValidActor(completedBy) || completedAt == default)
            return Invalid("A disposition result requires an attributed executor and completion time.");
        outcome = (outcome ?? string.Empty).Trim().ToLowerInvariant();
        failureCode = string.IsNullOrWhiteSpace(failureCode) ? null : failureCode.Trim();
        for (var index = 0; index < current.Attempts.Count; index++)
        {
            if (current.Attempts[index] is { Status: "failed" or "disposed" } prior &&
                prior.Outcome == outcome && prior.FailureCode == failureCode &&
                prior.CompletedBy == completedBy && prior.CompletedAt == completedAt &&
                (index == current.Attempts.Count - 1 ? expectedRevision <= Revision : expectedRevision < Revision))
                return Result.Success;
        }
        if (expectedRevision != Revision)
            return StaleRevision();
        if (current.Status != "executing" || current.Attempts.Count == 0 || current.Attempts[^1] is not
            { Status: "requested" } attempt)
            return Conflict("A disposition result requires an outstanding execution attempt.");
        if (outcome is not ("failed" or "disposed") ||
            outcome == "failed" && !Bounded(failureCode, 1, MaximumFailureCodeLength) ||
            outcome == "disposed" && failureCode is not null)
            return Invalid("A disposition result must be failed with a code or successfully disposed.");

        var completed = attempt with
        {
            Status = outcome,
            Outcome = outcome,
            FailureCode = failureCode,
            CompletedBy = completedBy,
            CompletedAt = completedAt,
        };
        var tombstone = outcome == "disposed"
            ? new ArtifactDispositionTombstoneView(current.ArtifactId, current.Source.ContentSha256,
                current.ContentLength, current.HandlingClass, current.RetentionPolicy,
                current.PeriodStart, current.PeriodEnd, current.RetainsThrough, current.Rationale,
                current.ApprovedBy, current.ApprovedAt, completedBy, completedAt)
            : null;
        var next = current with
        {
            Status = outcome,
            Revision = Revision + 1,
            Attempts = ReplaceLast(current.Attempts, completed),
            Tombstone = tombstone,
            UpdatedAt = completedAt,
        };
        RaiseEvent(new ArtifactDispositionResultRecorded(_tenantId, Id, next.Revision,
            MemberId(completedBy), next, completedAt));
        return Result.Success;
    }

    void Apply(ArtifactDispositionApproved ev) => _current = FreezeView(ev.State);

    void Apply(ArtifactDispositionExecutionRequested ev) => _current = FreezeView(ev.State);

    void Apply(ArtifactDispositionResultRecorded ev) => _current = FreezeView(ev.State);

    static RequestError? ValidateEligibility(ArtifactDispositionEligibilitySnapshot eligibility)
    {
        if (eligibility is null || eligibility.Source is null || eligibility.Source.TenantId == Uuid.Empty ||
            eligibility.Source.SourceId == Uuid.Empty ||
            eligibility.Source.SourceKind is not ("evidence_artifact" or "application_import") ||
            !ValidDigest(eligibility.Source.ContentSha256) || eligibility.Position == 0 ||
            eligibility.ContentLength <= 0 || eligibility.HandlingPolicyRevision <= 0 ||
            eligibility.ArtifactState is not ("available" or "quarantined") ||
            eligibility.ArtifactState == "quarantined" && eligibility.StateReason != "malware" ||
            !HandlingClasses.Contains(eligibility.HandlingClass) ||
            eligibility.RetentionBasisRecorded is false || !RetentionPolicies.Contains(eligibility.RetentionPolicy) ||
            eligibility.PeriodStart == default || eligibility.PeriodEnd == default ||
            eligibility.PeriodStart > eligibility.PeriodEnd || eligibility.PeriodEnd.Year > 9992 ||
            eligibility.RetainsThrough != eligibility.PeriodEnd.AddYears(7) ||
            eligibility.AsOf <= eligibility.RetainsThrough ||
            eligibility.ActiveHoldIds is null || eligibility.ActiveHoldIds.Count != 0 ||
            eligibility.HistoricalRelianceIds is null || eligibility.HistoricalRelianceIds.Count != 0 ||
            !eligibility.StorageDispositionReady)
            return new(RequestErrorKind.Conflict,
                "Disposition is blocked until retention elapsed, all holds and reliance ended, and storage is ready.");
        return null;
    }

    static ArtifactDispositionView FromEligibility(ArtifactDispositionEligibilitySnapshot source,
        Uuid dispositionId, string rationale, ActorReference approvedBy, DateTimeOffset approvedAt) =>
        new(source.Source.TenantId, dispositionId, source.Source.SourceId, "approved", 1,
            source.Source with { }, source.Position, source.ContentLength, source.ArtifactState,
            source.StateReason, source.HandlingPolicyRevision, source.HandlingClass,
            source.RetentionBasisRecorded,
            source.RetentionPolicy, source.PeriodStart, source.PeriodEnd, source.RetainsThrough,
            source.AsOf, FreezeIds(source.ActiveHoldIds), FreezeIds(source.HistoricalRelianceIds),
            rationale, approvedBy, approvedAt, [], null, approvedAt);

    static bool SameEligibility(ArtifactDispositionView state,
        ArtifactDispositionEligibilitySnapshot eligibility) => eligibility is not null &&
        state.Source == eligibility.Source && state.ContentLength == eligibility.ContentLength &&
        state.ArtifactState == eligibility.ArtifactState && state.StateReason == eligibility.StateReason &&
        state.HandlingPolicyRevision == eligibility.HandlingPolicyRevision &&
        state.HandlingClass == eligibility.HandlingClass &&
        state.RetentionBasisRecorded == eligibility.RetentionBasisRecorded &&
        state.RetentionPolicy == eligibility.RetentionPolicy && state.PeriodStart == eligibility.PeriodStart &&
        state.PeriodEnd == eligibility.PeriodEnd && state.RetainsThrough == eligibility.RetainsThrough &&
        state.ActiveHoldIds.SequenceEqual(eligibility.ActiveHoldIds) &&
        state.HistoricalRelianceIds.SequenceEqual(eligibility.HistoricalRelianceIds) &&
        eligibility.Position >= state.SourcePosition && eligibility.AsOf >= state.ApprovedAsOf &&
        eligibility.StorageDispositionReady;

    static ArtifactDispositionView FreezeView(ArtifactDispositionView state) => state with
    {
        Source = state.Source with { },
        ActiveHoldIds = FreezeIds(state.ActiveHoldIds),
        HistoricalRelianceIds = FreezeIds(state.HistoricalRelianceIds),
        Attempts = Array.AsReadOnly(state.Attempts.ToArray()),
    };

    static ReadOnlyCollection<ArtifactDispositionAttemptView> Append(
        IReadOnlyList<ArtifactDispositionAttemptView> attempts, ArtifactDispositionAttemptView attempt) =>
        Array.AsReadOnly(attempts.Append(attempt).ToArray());

    static ReadOnlyCollection<ArtifactDispositionAttemptView> ReplaceLast(
        IReadOnlyList<ArtifactDispositionAttemptView> attempts, ArtifactDispositionAttemptView last) =>
        Array.AsReadOnly(attempts.Take(attempts.Count - 1).Append(last).ToArray());

    static ReadOnlyCollection<Uuid> FreezeIds(IEnumerable<Uuid> ids) =>
        Array.AsReadOnly(ids.OrderBy(static id => id.ToString(), StringComparer.Ordinal).ToArray());

    static Uuid? MemberId(ActorReference actor) => Uuid.TryParse(actor.Id, out var id) ? id : null;

    static bool ValidMember(ActorReference actor) => actor is { Kind: "member", Display.Length: > 0 and <= 200 } &&
        Uuid.TryParse(actor.Id, out var memberId) && memberId != Uuid.Empty;

    static bool ValidActor(ActorReference? actor) => actor is { Kind: "member", Display.Length: > 0 and <= 200 } &&
        Uuid.TryParse(actor.Id, out var memberId) && memberId != Uuid.Empty ||
        actor is { Kind: "system_process", Display.Length: > 0 and <= 200 } &&
        actor.Id.StartsWith("reactor:", StringComparison.Ordinal);

    static bool ValidDigest(string? value) => value is { Length: 64 } && value.All(static character =>
        character is >= '0' and <= '9' or >= 'a' and <= 'f');

    static bool Bounded(string? value, int minimum, int maximum) => value is not null &&
        value.Trim().Length >= minimum && value.Trim().Length <= maximum;

    static Result Missing() => Result.Failure(new RequestError(RequestErrorKind.NotFound,
        "The artifact disposition was not found."));

    static Result Invalid(string message) => Result.Failure(new RequestError(RequestErrorKind.Validation, message));

    static Result Conflict(string message) => Result.Failure(new RequestError(RequestErrorKind.Conflict, message));

    Result StaleRevision() => Conflict($"The disposition revision is {Revision}.");
}
