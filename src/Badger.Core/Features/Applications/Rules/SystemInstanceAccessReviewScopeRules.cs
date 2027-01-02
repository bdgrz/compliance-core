using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Applications.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Handlers;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.Applications.Rules;

/// <summary>
/// Pure rules and effective-dated history composition for one system instance
/// (M0-D05). A new decision supersedes; it never edits a prior one.
/// </summary>
public sealed class SystemInstanceAccessReviewScopeRules
{
    public const string Included = "included";
    public const string Excluded = "excluded";

    readonly Uuid _tenantId;
    readonly List<AccessReviewScopeDecisionView> _decisions = [];

    public IReadOnlyList<AccessReviewScopeDecisionView> Decisions => _decisions;

    public Uuid Id { get; }

    public SystemInstanceAccessReviewScopeRules(Uuid tenantId, Uuid systemInstanceId) =>
        (_tenantId, Id) = (tenantId, systemInstanceId);

    /// <summary>Returns the latest decision whose effective date is not after <paramref name="asOf"/>.</summary>
    public AccessReviewScopeDecisionView? EffectiveAt(DateTimeOffset asOf) =>
        AccessReviewScopeStatus.EffectiveAt(_decisions, asOf);

    public AccessReviewScopeView ToView(Uuid applicationId, DateTimeOffset asOf)
    {
        var effective = EffectiveAt(asOf);
        return new AccessReviewScopeView(_tenantId, applicationId, Id, asOf,
            effective?.Decision ?? AccessReviewScopeStatus.Unresolved, effective, [.. _decisions]);
    }

    public Result<AccessReviewScopeDecisionView> Decide(DeclaredSystemInstance instance,
        long expectedDecisionCount, Uuid decisionId, string decision, string reason,
        DateTimeOffset effectiveFrom, DateTimeOffset? reviewBy, Uuid approverMemberId,
        string approverDisplay, DateTimeOffset decidedAt, SeparationOfDutiesWaiver? waiver)
    {
        ArgumentNullException.ThrowIfNull(instance);
        if (!instance.IsCreated)
            return Result<AccessReviewScopeDecisionView>.Failure(new RequestError(
                RequestErrorKind.NotFound, "The system instance was not found."));
        return Decide(ScopedSystemInstance.From(instance), expectedDecisionCount, decisionId,
            decision, reason, effectiveFrom, reviewBy, approverMemberId, approverDisplay,
            decidedAt, waiver);
    }

    /// <summary>
    /// Decides scope for a registered or legacy application-stream instance at its exact revision.
    /// </summary>
    public Result<AccessReviewScopeDecisionView> Decide(ScopedSystemInstance instance,
        long expectedDecisionCount, Uuid decisionId, string decision, string reason,
        DateTimeOffset effectiveFrom, DateTimeOffset? reviewBy, Uuid approverMemberId,
        string approverDisplay, DateTimeOffset decidedAt, SeparationOfDutiesWaiver? waiver)
    {
        ArgumentNullException.ThrowIfNull(instance);
        var retry = _decisions.FirstOrDefault(existing => existing.DecisionId == decisionId);
        if (retry is not null)
            return Result<AccessReviewScopeDecisionView>.Success(retry);
        var failure = Validate(instance, expectedDecisionCount, decision, reason, effectiveFrom,
            reviewBy, approverMemberId, decidedAt, waiver);
        if (failure is not null)
            return Result<AccessReviewScopeDecisionView>.Failure(failure);
        var normalizedDisplay = approverDisplay.Trim();
        var view = new AccessReviewScopeDecisionView(_tenantId, instance.ApplicationId, Id,
            instance.Revision, decisionId, _decisions.Count + 1, decision, reason.Trim(), effectiveFrom,
            reviewBy, ActorReference.ForMember(approverMemberId, normalizedDisplay), decidedAt, waiver?.Id);
        _decisions.Add(view);
        return Result<AccessReviewScopeDecisionView>.Success(view);
    }

    RequestError? Validate(ScopedSystemInstance instance, long expectedDecisionCount,
        string decision, string reason, DateTimeOffset effectiveFrom, DateTimeOffset? reviewBy,
        Uuid approverMemberId, DateTimeOffset decidedAt, SeparationOfDutiesWaiver? waiver)
    {
        if (instance.Id != Id)
            return new RequestError(RequestErrorKind.NotFound, "The system instance was not found.");
        if (instance.IsRetired)
            return new RequestError(RequestErrorKind.Conflict,
                "A retired system instance cannot receive a new scope decision.");
        if (decision is not (Included or Excluded))
            return new RequestError(RequestErrorKind.Validation,
                "The decision must be included or excluded.");
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 2000)
            return new RequestError(RequestErrorKind.Validation,
                "A scope decision requires a reason of at most 2000 characters.");
        if (reviewBy is { } review && review <= effectiveFrom)
            return new RequestError(RequestErrorKind.Validation,
                "The review date must be after the effective date.");
        if (expectedDecisionCount != _decisions.Count)
            return new RequestError(RequestErrorKind.Conflict,
                $"The instance has {_decisions.Count} scope decisions; expected {expectedDecisionCount}.");
        if (_decisions.Count > 0 && effectiveFrom < _decisions[^1].EffectiveFrom)
            return new RequestError(RequestErrorKind.Validation,
                "A new scope decision cannot take effect before the decision it supersedes.");

        // Separation of duties (M0-D03, M0-D05): the registrant and current access owner may
        // approve scope only with an independently approved exact-scope waiver.
        var conflict = approverMemberId == instance.RegisteredByMemberId ||
                       instance.AccessOwnerMemberIds.Contains(approverMemberId);
        if (!conflict)
            return waiver is null ? null : new RequestError(RequestErrorKind.Forbidden,
                "A separation-of-duties waiver may only be used for a current conflict.");
        var scope = new SeparationOfDutiesWaiverScope(
            SeparationOfDutiesRecordTypes.SystemInstanceAccessReviewScope, Id, Id,
            instance.Revision, SeparationOfDutiesActions.Approve);
        return waiver is not null && waiver.TenantId == _tenantId &&
               waiver.Allows(scope, approverMemberId, decidedAt)
            ? null
            : new RequestError(RequestErrorKind.Forbidden,
                "The registrant or access owner cannot approve the system instance's access-review scope without an active exact-scope waiver.");
    }
}
