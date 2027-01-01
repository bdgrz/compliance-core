using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.History;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Commitments.Services;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Services;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Services;
using Badger.Features.Policies.Rules;
using Badger.Features.PolicyDistribution.Rules;
using Badger.Features.PolicyDistribution.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Work.Projections;
using Badger.Features.Work.Rules;
using Badger.Features.Work.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Boundaries.Readers;
using Badger.Features.Commitments.Readers;
using Badger.Features.ControlMappings.Readers;
using Badger.Features.Controls.Readers;
using Badger.Features.Evaluations.Readers;
using Badger.Features.Evidence.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Operations.Readers;
using Badger.Features.Policies.Readers;
using Badger.Features.PolicyDistribution.Readers;
using Badger.Features.Providers.Projections;
using Badger.Features.Remediation.Readers;
using Badger.Features.Risks.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Aggregates;
using Badger.Features.Work.Commands;
namespace Badger.Features.Work.Readers;

/// <summary>
///     Joins source-derived work with recorded accountability and answers, for one actor, which
///     items exist for them. Eligibility comes from the source workflow: the holder or backup of
///     the work, directly or through current team membership, as an active client member, and never
///     a member the source's separation of duties excludes. Scoped per request, it memoizes holder,
///     membership, and eligibility answers so each is hydrated at most once.
/// </summary>
public sealed partial class WorkQueueReader(IAggregateReader reader, WorkAssignmentReader assignments, ControlReader controlSources, PolicyReader policySources, OperatingAuthority authority,
    TimeProvider clock, WorkQueueReadConsistency queueConsistency,
    ICampaignDirectoryReader? campaigns = null,
    IBoundaryDirectoryReader? boundaries = null,
    IPolicyDirectoryReader? policies = null,
    PolicyDirectoryReadConsistency? policyConsistency = null,
    ICommitmentDraftDirectoryReader? commitments = null,
    CommitmentDraftListReadConsistency? commitmentConsistency = null,
    IControlDraftDirectoryReader? controls = null,
    ControlDraftListReadConsistency? controlConsistency = null,
    ControlActivationReleaseGate? controlActivationGate = null,
    ControlLifecycleReleaseGate? controlLifecycleGate = null,
    IRiskDraftDirectoryReader? risks = null,
    RiskDraftListReadConsistency? riskConsistency = null,
    CampaignDirectoryReadConsistency? campaignConsistency = null,
    IEnumerable<IAccountableWorkItemDirectoryReader>? accountableWorkItems = null,
    AccessReviewQueueEligibility? accessReviewQueueEligibility = null,
    ControlOperationsReader? operatingReader = null,
    FindingReader? findings = null,
    CampaignSource? campaignSource = null,
    ControlMappingReader? mappingReader = null,
    ApplicabilityReader? applicabilityReader = null,
    ControlEvaluationReader? evaluationReader = null,
    RiskGovernanceReader? riskGovernance = null,
    EvidenceRequestReader? evidenceRequests = null,
    CommitmentReader? commitmentSources = null,
    BoundaryReader? boundarySources = null,
    RiskEvaluationReader? riskEvaluations = null,
    RiskMethodReader? riskMethods = null,
    IPermissionAuthorizer? sourcePermissions = null)
{
    public const int SystemEscalationDays = 7;
    public const int DefaultHorizonDays = 30;

    readonly Dictionary<(OperatingHolder Holder, Uuid MemberId), bool> _holds = [];
    readonly Dictionary<Uuid, bool> _active = [];
    readonly Dictionary<Uuid, bool> _teamOversight = [];
    readonly Dictionary<Uuid, bool> _canAuthorManagement = [];
    readonly Dictionary<(Uuid WorkItemId, Uuid MemberId), bool> _eligible = [];
    readonly Dictionary<(Uuid WorkItemId, Uuid MemberId), bool> _proxyAllowed = [];
    readonly IAccountableWorkItemDirectoryReader[] _accountableWorkItems =
        accountableWorkItems?.OrderBy(static reader => reader.ProjectorName,
            StringComparer.Ordinal).ToArray() ?? [];

    internal ValueTask<Result<WorkQueueSnapshot>> ReadAsync(Uuid tenantId, Uuid programId,
        OperationsActor actor, int horizonDays, CancellationToken ct) =>
        ReadAsync(tenantId, programId, actor, horizonDays, null, null, ct);

    /// <summary>Reads the current queue using the digest's frozen member-local selection date.</summary>
    internal ValueTask<Result<WorkQueueSnapshot>> ReadForDigestAsync(Uuid tenantId,
        Uuid programId, OperationsActor actor, DateOnly selectionDate, int horizonDays,
        CancellationToken ct) =>
        ReadAsync(tenantId, programId, actor, horizonDays, null, selectionDate, ct);

    /// <summary>Internal source-checked scheduler read; it is never a caller visibility grant.</summary>
    internal ValueTask<Result<WorkQueueSnapshot>> ReadForEscalationAsync(Uuid tenantId, Uuid programId,
        Uuid? workItemId, CancellationToken ct) =>
        ReadAsync(tenantId, programId, default, DefaultHorizonDays, workItemId, null, ct, scheduler: true);

    /// <summary>Resolves one work item the actor may see, loading only that item's eligibility.</summary>
    internal async ValueTask<Result<(WorkQueueSnapshot Snapshot, WorkQueueEntry Entry)>> FindAsync(
        Uuid tenantId, Uuid programId, OperationsActor actor, Uuid workItemId,
        CancellationToken ct)
    {
        var result = await ReadAsync(tenantId, programId, actor,
            ControlCadenceSchedule.MaximumDueWithinDays, workItemId, null, ct).ConfigureAwait(false);
        if (!result.IsSuccess)
            return Result<(WorkQueueSnapshot, WorkQueueEntry)>.Failure(result.Error);
        var snapshot = result.Value;
        return snapshot.Entries.Count == 1
            ? Result<(WorkQueueSnapshot, WorkQueueEntry)>.Success((snapshot, snapshot.Entries[0]))
            : Result<(WorkQueueSnapshot, WorkQueueEntry)>.Failure(WorkQueueSnapshot.NotFound());
    }

    async ValueTask<Result<WorkQueueSnapshot>> ReadAsync(Uuid tenantId, Uuid programId,
        OperationsActor actor, int horizonDays, Uuid? workItemId,
        DateOnly? todayOverride, CancellationToken ct, bool scheduler = false)
    {
        try
        {
            return await ReadCoreAsync(tenantId, programId, actor, horizonDays, workItemId, todayOverride, scheduler, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException error)
        {
            return Result<WorkQueueSnapshot>.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The work assignment history cannot be verified: {error.Message}", error is ImmutableContentUnavailableException));
        }
    }

    async ValueTask<Result<WorkQueueSnapshot>> ReadCoreAsync(Uuid tenantId, Uuid programId,
        OperationsActor actor, int horizonDays, Uuid? workItemId,
        DateOnly? todayOverride, bool scheduler, CancellationToken ct)
    {
        var captured = await queueConsistency.CaptureAsync(tenantId, ct).ConfigureAwait(false);
        if (!captured.IsSuccess)
            return Result<WorkQueueSnapshot>.Failure(captured.Error);

        var now = clock.GetUtcNow();
        var today = todayOverride ?? DateOnly.FromDateTime(now.UtcDateTime);
        var projectedKinds = _accountableWorkItems.SelectMany(static reader =>
                reader.ProjectedKinds).ToHashSet(StringComparer.Ordinal);
        var work = await WorkSource.LoadAsync(reader, controlSources, findings, riskGovernance, evidenceRequests, operatingReader,
            mappingReader, applicabilityReader, evaluationReader, tenantId, programId, today,
            today.AddDays(horizonDays), now, workItemId, boundaries,
            projectedKinds, ct, boundarySources)
            .ConfigureAwait(false);
        if (!work.IsSuccess)
            return Result<WorkQueueSnapshot>.Failure(work.Error);
        var candidates = work.Value.ToList();
        foreach (var workItems in _accountableWorkItems)
        {
            var projected = await workItems.LoadProgramAsync(tenantId, programId, now,
                today.AddDays(horizonDays), workItemId, ct).ConfigureAwait(false);
            if (!projected.IsSuccess)
                return Result<WorkQueueSnapshot>.Failure(projected.Error);
            candidates.AddRange(projected.Value.Where(candidate =>
                workItemId is not { } wanted || candidate.WorkItemId == wanted));
        }
        if (campaigns is not null && !PolicyCampaignWork.IsFullyProjected(projectedKinds))
        {
            var consistency = campaignConsistency ?? throw new InvalidOperationException(
                "Campaign work requires campaign-directory read consistency.");
            var source = campaignSource ?? throw new InvalidOperationException(
                "Campaign work requires the campaign source.");
            var campaignWork = await PolicyCampaignWork.LoadAsync(reader, source, campaigns, consistency,
                tenantId, programId, today, ct).ConfigureAwait(false);
            if (!campaignWork.IsSuccess)
                return Result<WorkQueueSnapshot>.Failure(campaignWork.Error);
            candidates.AddRange(campaignWork.Value
                .Where(candidate => !projectedKinds.Contains(candidate.Kind) &&
                                    (workItemId is not { } wanted || candidate.WorkItemId == wanted)));
        }
        if (policies is not null && !PolicyDecisionWork.IsFullyProjected(projectedKinds))
        {
            var decisions = await PolicyDecisionWork.LoadAsync(policySources, policies, policyConsistency,
                tenantId, programId, today, today.AddDays(horizonDays), workItemId, ct)
                .ConfigureAwait(false);
            if (!decisions.IsSuccess)
                return Result<WorkQueueSnapshot>.Failure(decisions.Error);
            candidates.AddRange(decisions.Value.Where(candidate =>
                !projectedKinds.Contains(candidate.Kind)));
        }
        if (commitments is not null &&
            !CommitmentDecisionWork.IsFullyProjected(projectedKinds))
        {
            if (commitmentSources is null)
                return Result<WorkQueueSnapshot>.Failure(new RequestError(RequestErrorKind.Conflict,
                    "The authoritative commitment source reader is unavailable.", true));
            var decisions = await CommitmentDecisionWork.LoadAsync(commitmentSources, commitments,
                commitmentConsistency, tenantId, programId, now, workItemId, ct)
                .ConfigureAwait(false);
            if (!decisions.IsSuccess)
                return Result<WorkQueueSnapshot>.Failure(decisions.Error);
            candidates.AddRange(decisions.Value.Where(candidate =>
                !projectedKinds.Contains(candidate.Kind)));
        }
        if (controls is not null && !ControlDecisionWork.IsFullyProjected(projectedKinds))
        {
            var decisions = await ControlDecisionWork.LoadAsync(controlSources, controls,
                controlConsistency, authority, tenantId, programId, now, workItemId,
                controlActivationGate?.IsEnabled == true,
                controlLifecycleGate?.IsEnabled == true, ct).ConfigureAwait(false);
            if (!decisions.IsSuccess)
                return Result<WorkQueueSnapshot>.Failure(decisions.Error);
            candidates.AddRange(decisions.Value);
        }
        if (risks is not null && !RiskAcceptanceWork.IsFullyProjected(projectedKinds))
        {
            var decisions = await RiskAcceptanceWork.LoadAsync(reader,
                riskGovernance ?? throw new InvalidOperationException("Risk work requires the risk governance reader."),
                risks, riskConsistency,
                tenantId, programId, now, workItemId, riskEvaluations, riskMethods, ct).ConfigureAwait(false);
            if (!decisions.IsSuccess)
                return Result<WorkQueueSnapshot>.Failure(decisions.Error);
            candidates.AddRange(decisions.Value);
        }
        var manages = !scheduler && await authority.ManagesProgramAsync(tenantId, actor, programId, ct)
            .ConfigureAwait(false);
        var entries = new List<WorkQueueEntry>();
        foreach (var candidate in candidates)
        {
            var assignment = await reader.HydrateAsync(new WorkItemAssignment(tenantId,
                programId, candidate.WorkItemId), ct).ConfigureAwait(false);
            var currentState = (await assignments.ReadAsync(assignment, ct).ConfigureAwait(false)).State;
            var legacyState = currentState.Revision == 0
                ? (await assignments.ReadLegacyAsync(tenantId, programId, candidate.WorkItemId, ct).ConfigureAwait(false)).State
                : WorkAssignmentState.Empty;
            var state = currentState.Revision == 0 ? legacyState : currentState;
            var accessReviewWork = AccessReviewCampaignWork.IsReview(candidate.Kind) ||
                                   AccessReviewCampaignWork.IsRemediation(candidate.Kind);
            var responsibilityEligible = accessReviewWork &&
                candidate.Responsible.Kind == OperatingAuthority.MemberHolder &&
                await IsResponsibilityAvailableAsync(tenantId, candidate,
                    candidate.Responsible.Id, ct).ConfigureAwait(false);
            var assignee = await AssigneeAsync(tenantId, candidate, state, ct).ConfigureAwait(false);
            var item = Compose(candidate, state, assignee, today) with
            {
                IsOrphaned = accessReviewWork && !responsibilityEligible,
            };
            if (scheduler)
            {
                entries.Add(new WorkQueueEntry(candidate, state, legacyState, item, false, false, assignment));
                continue;
            }
            var eligible = await IsEligibleAsync(tenantId, candidate, actor.MemberId, ct)
                .ConfigureAwait(false);
            var sourceVisible = await CanReadSourceAsync(tenantId, candidate, actor.MemberId, ct)
                .ConfigureAwait(false);
            var inTeam = candidate.Responsible.Kind == OperatingAuthority.TeamHolder &&
                         await HoldsAsync(tenantId, candidate.Responsible, actor.MemberId, ct)
                             .ConfigureAwait(false);
            var oversees = manages || inTeam &&
                await CanOverseeTeamAsync(tenantId, actor, ct).ConfigureAwait(false);
            if (sourceVisible && (eligible || assignee == actor.MemberId ||
                oversees && !RiskAcceptanceWork.HasRestrictedAuthority(candidate) &&
                (candidate.Kind != FindingClosureWork.Kind || eligible)))
                entries.Add(new WorkQueueEntry(candidate, state, legacyState, item, eligible,
                    inTeam, assignment));
        }
        var ordered = entries
            .OrderBy(static entry => entry.Item.DueOn is null)
            .ThenBy(static entry => entry.Item.DueOn)
            .ThenBy(static entry => MaterialityRank(entry.Item.Materiality))
            .ThenBy(static entry => entry.Item.CreatedAt)
            .ThenBy(static entry => entry.Item.WorkItemId.ToString(), StringComparer.Ordinal)
            .ToArray();
        var confirmed = await queueConsistency.ConfirmUnchangedAndCaughtUpAsync(tenantId,
            captured.Value, ct).ConfigureAwait(false);
        if (!confirmed.IsSuccess)
            return Result<WorkQueueSnapshot>.Failure(confirmed.Error);
        return Result<WorkQueueSnapshot>.Success(new WorkQueueSnapshot(today, manages, ordered));
    }

    /// <summary>
    ///     A recorded assignee who is still eligible, otherwise the direct member holder when
    ///     eligible, otherwise unassigned.
    /// </summary>
    async ValueTask<Uuid?> AssigneeAsync(Uuid tenantId, WorkCandidate candidate,
        WorkAssignmentState state, CancellationToken ct)
    {
        if (state.AssigneeMemberId is { } recorded &&
            await IsEligibleAsync(tenantId, candidate, recorded, ct).ConfigureAwait(false))
            return recorded;
        if (candidate.Responsible.Kind == OperatingAuthority.MemberHolder &&
            await IsResponsibilityAvailableAsync(tenantId, candidate, candidate.Responsible.Id, ct)
                .ConfigureAwait(false))
            return candidate.Responsible.Id;
        return null;
    }

    async ValueTask<bool> IsResponsibilityAvailableAsync(Uuid tenantId,
        WorkCandidate candidate, Uuid memberId, CancellationToken ct)
    {
        if (!candidate.RequiresSeparationOfDutiesWaiver || !candidate.Excluded.Contains(memberId))
            return await IsEligibleAsync(tenantId, candidate, memberId, ct).ConfigureAwait(false);
        return await IsEligibleWithoutSeparationOfDutiesAsync(tenantId, candidate, memberId, ct)
            .ConfigureAwait(false);
    }

    /// <summary>Whether the source workflow would accept this member performing the work.</summary>
    public async ValueTask<bool> IsEligibleAsync(Uuid tenantId, WorkCandidate candidate,
        Uuid memberId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        var key = (candidate.WorkItemId, memberId);
        if (_eligible.TryGetValue(key, out var known))
            return known;
        var eligible = !candidate.Excluded.Contains(memberId) &&
                       await IsEligibleWithoutSeparationOfDutiesAsync(tenantId, candidate,
                           memberId, ct).ConfigureAwait(false);
        _eligible[key] = eligible;
        return eligible;
    }

    async ValueTask<bool> IsEligibleWithoutSeparationOfDutiesAsync(Uuid tenantId,
        WorkCandidate candidate, Uuid memberId, CancellationToken ct)
    {
        var eligible = (await HoldsAsync(tenantId, candidate.Responsible, memberId, ct)
                            .ConfigureAwait(false) ||
                        candidate.Backup is { } backup &&
                        await HoldsAsync(tenantId, backup, memberId, ct).ConfigureAwait(false)) &&
                       await IsActiveMemberAsync(tenantId, memberId, ct).ConfigureAwait(false);
        if (eligible && PolicyCampaignWork.RequiresProgramManagement(candidate))
            eligible = candidate.Backup is { Kind: OperatingAuthority.ProgramRecorderHolder } manager &&
                       await HoldsAsync(tenantId, manager, memberId, ct).ConfigureAwait(false);
        if (eligible && candidate.RequiredManagementProgramId is { } requiredProgram)
            eligible = await HoldsAsync(tenantId,
                new OperatingHolder(OperatingAuthority.ProgramManagerHolder, requiredProgram), memberId, ct)
                .ConfigureAwait(false);
        if (eligible && (AccessReviewCampaignWork.IsReview(candidate.Kind) ||
                         AccessReviewCampaignWork.IsRemediation(candidate.Kind)))
        {
            if (accessReviewQueueEligibility is null ||
                candidate.ProgramId is not { } programId ||
                candidate.RestrictedSystemInstanceId is not { } systemInstanceId)
                eligible = false;
            else if (AccessReviewCampaignWork.IsReview(candidate.Kind))
                eligible = await accessReviewQueueEligibility.CanReviewAsync(tenantId,
                    programId, memberId, systemInstanceId, ct).ConfigureAwait(false);
            else
                eligible = await accessReviewQueueEligibility.CanRemediateAsync(tenantId,
                    programId, memberId, systemInstanceId, ct).ConfigureAwait(false);
        }
        if (eligible && candidate.Kind == FindingClosureWork.Kind)
        {
            var member = await reader.HydrateAsync(Member.ForVerification(tenantId, memberId), ct).ConfigureAwait(false);
            eligible = sourcePermissions is not null && member.IsRegistered && member.UserId != Uuid.Empty &&
                await sourcePermissions.IsAllowedAsync(tenantId, member.UserId, memberId,
                    Badger.Features.Remediation.Contracts.FindingClosurePermissions.Review, ct).ConfigureAwait(false);
        }
        if (eligible)
            eligible = await CanAssignAsync(tenantId, candidate, memberId, ct).ConfigureAwait(false);
        return eligible;
    }

    async ValueTask<bool> CanReadSourceAsync(Uuid tenantId, WorkCandidate candidate,
        Uuid memberId, CancellationToken ct)
    {
        if (!AccessReviewCampaignWork.IsReview(candidate.Kind) &&
            !AccessReviewCampaignWork.IsRemediation(candidate.Kind))
            return candidate.RestrictedSystemInstanceId is null;
        if (accessReviewQueueEligibility is null ||
            candidate.ProgramId is not { } programId ||
            candidate.RestrictedSystemInstanceId is not { } systemInstanceId)
            return false;
        return await accessReviewQueueEligibility.CanReadAsync(tenantId, programId,
            memberId, systemInstanceId, ct).ConfigureAwait(false);
    }

    internal async ValueTask<bool> CanAssignAsync(Uuid tenantId, WorkCandidate candidate,
        Uuid memberId, CancellationToken ct)
    {
        if (candidate.Kind == PolicyCampaignWork.Acknowledgement && candidate.NextAction == "record_acknowledgement")
        {
            var key = (candidate.WorkItemId, memberId);
            if (_proxyAllowed.TryGetValue(key, out var known))
                return known;
            if (candidate.AcknowledgementPerson is not { } person)
                return _proxyAllowed[key] = false;
            var member = await reader.HydrateAsync(Member.ForVerification(tenantId, memberId), ct)
                .ConfigureAwait(false);
            if (!member.IsRegistered || member.UserId == Uuid.Empty ||
                RbacIds.Member(tenantId, member.UserId) != memberId)
                return _proxyAllowed[key] = false;
            var eligibility = await new PolicyAcknowledgementRecorderGuard(reader,
                    new ClientManagementIndependenceGuard(reader))
                .EvaluateCapturedAsync(tenantId, member.UserId, person, ct).ConfigureAwait(false);
            return _proxyAllowed[key] = eligibility.CanRecordProxy;
        }
        return !WorkSourceManagement.IsManagementMutation(candidate) ||
               await CanAuthorManagementAsync(tenantId, memberId, ct).ConfigureAwait(false);
    }

    async ValueTask<bool> CanAuthorManagementAsync(Uuid tenantId, Uuid memberId, CancellationToken ct)
    {
        if (_canAuthorManagement.TryGetValue(memberId, out var allowed))
            return allowed;
        var member = await reader.HydrateAsync(Member.ForVerification(tenantId, memberId), ct)
            .ConfigureAwait(false);
        allowed = member.IsRegistered && member.UserId != Uuid.Empty &&
                  RbacIds.Member(tenantId, member.UserId) == memberId &&
                  await new ClientManagementIndependenceGuard(reader)
                      .CanAuthorAsync(tenantId, member.UserId, ct).ConfigureAwait(false);
        _canAuthorManagement[memberId] = allowed;
        return allowed;
    }

    async ValueTask<bool> HoldsAsync(Uuid tenantId, OperatingHolder holder, Uuid memberId,
        CancellationToken ct)
    {
        var key = (holder, memberId);
        if (!_holds.TryGetValue(key, out var holds))
        {
            try
            {
                holds = await authority.HoldsAsync(tenantId, holder, memberId, ct).ConfigureAwait(false);
            }
            catch (MemberHistoryIntegrityException)
            {
                holds = false;
            }
            _holds[key] = holds;
        }
        return holds;
    }

    async ValueTask<bool> CanOverseeTeamAsync(Uuid tenantId, OperationsActor actor, CancellationToken ct)
    {
        if (_teamOversight.TryGetValue(actor.MemberId, out var allowed))
            return allowed;
        try
        {
            var member = await reader.HydrateAsync(Member.ForVerification(tenantId, actor.MemberId), ct)
                .ConfigureAwait(false);
            allowed = member.IsRegistered && !member.IsSuspended && !member.IsDeprovisioned &&
                      member.Affiliation != "firm_staff" && member.UserId != Uuid.Empty &&
                      member.UserId == actor.UserId && RbacIds.Member(tenantId, member.UserId) == actor.MemberId;
        }
        catch (MemberHistoryIntegrityException)
        {
            allowed = false;
        }
        _teamOversight[actor.MemberId] = allowed;
        return allowed;
    }

    async ValueTask<bool> IsActiveMemberAsync(Uuid tenantId, Uuid memberId, CancellationToken ct)
    {
        if (!_active.TryGetValue(memberId, out var active))
        {
            try
            {
                active = await authority.IsActiveAsync(tenantId,
                    new OperatingHolder(OperatingAuthority.MemberHolder, memberId), ct).ConfigureAwait(false);
            }
            catch (MemberHistoryIntegrityException)
            {
                active = false;
            }
            _active[memberId] = active;
        }
        return active;
    }

    /// <summary>The item as read; escalation is visible only after its owning fact commits.</summary>
    public static WorkQueueItemView Compose(WorkCandidate candidate, WorkAssignmentState state,
        Uuid? assignee, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        ArgumentNullException.ThrowIfNull(state);
        var escalatedBy = state.Escalated
            ? state.History.LastOrDefault(entry => entry.Action == WorkItemAssignment.Escalate)?.By.Kind == "system_process"
                ? "system" : "member"
            : null;
        return new WorkQueueItemView(candidate.WorkItemId, candidate.Kind, candidate.SourceId,
            candidate.ControlId, candidate.FindingId, candidate.Summary, candidate.Reason,
            candidate.DueOn, candidate.DueOn < today, candidate.Materiality,
            candidate.NextAction, candidate.ActionPath, candidate.Responsible, assignee,
            state.Revision, escalatedBy is not null, escalatedBy, candidate.CreatedAt)
        {
            RequiresSeparationOfDutiesWaiver = candidate.RequiresSeparationOfDutiesWaiver,
        };
    }

    static int MaterialityRank(string? materiality) => materiality switch
    {
        "high" => 0,
        "medium" => 1,
        "low" => 2,
        _ => 3,
    };
}
