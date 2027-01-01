using Badger.Execution.Persistence;
using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Contracts;
using Badger.Features.Work.History;
using Badger.Features.Work.Models;
using Badger.Features.Work.Processes;
using Badger.Features.Work.Services;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Events;
namespace Badger.Features.Work.Aggregates;

/// <summary>Bounded current and explicit selected attempt authority; full attempts remain external immutable history.</summary>
public sealed partial class WeeklyWorkDigest : Aggregate
{
    public const string SchedulerProcessId = WeeklyWorkDigestRules.SchedulerProcessId;
    public const string DeliveryProcessId = WeeklyWorkDigestRules.DeliveryProcessId;
    public const string Area = "weekly-work-digests";
    readonly Uuid _tenant;
    readonly int _selectedAttempt;
    WorkDigestDeliveryAttemptView? _latest;
    WorkDigestDeliveryAttemptView? _selected;
    public WeeklyWorkDigest(Uuid tenantId, Uuid digestId, int selectedAttempt = 0,
        Uuid selectedCommandId = default, string? selectedCommandKind = null,
        Uuid deliveryMember = default, DateOnly deliveryWeek = default)
        : base(digestId, new EventStreamAddress(tenantId.ToString(), Area, digestId.ToString()))
    {
        (_tenant, _selectedAttempt) = (tenantId, selectedAttempt);
        (_deliveryMember, _deliveryWeek) = (deliveryMember, deliveryWeek);
        Acceptance = new NativeAcceptance(selectedCommandId, selectedCommandKind);
        On<WeeklyWorkDigestScheduled>(ApplyFact);
        On<WeeklyWorkDigestDeliveryRequested>(ApplyFact);
        On<WeeklyWorkDigestDeliveryRecorded>(ApplyFact);
        On<WeeklyWorkDigestDeliverySuppressed>(ApplyFact);
        On<WorkDigestDispatchScheduled>(ApplyDeliveryTechnical);
        On<WorkDigestDispatchAttemptStarted>(ApplyDeliveryTechnical);
        On<WorkDigestDispatchOutcomeRecorded>(ApplyDeliveryTechnical);
        On<WeeklyWorkDigestSent>(ApplyWeeklySent);
        On<WeeklyWorkDigestSkipped>(ApplyWeeklySkipped);
    }
    public Uuid TenantId => _tenant;
    public NativeAcceptance Acceptance { get; }
    public WeeklyWorkDigestHeader? Header { get; private set; }
    public long Revision => DeliveryMode ? checked((long)Version) : Header?.Revision ?? 0;
    public string Status => _deliveryState?.Status ?? Header?.Status ?? "missing";
    public Uuid MemberId => DeliveryMode ? _deliveryMember : Header?.MemberId ?? Uuid.Empty;
    public DateOnly WeekStarting => DeliveryMode ? _deliveryWeek : Header?.WeekStarting ?? default;
    public WorkDigestDeliveryAttemptView? LatestAttempt => _latest;
    public WorkDigestDeliveryAttemptView? SelectedAttempt => _selectedAttempt == _latest?.Number ? _latest : _selected;
    public int SelectedAttemptNumber => _selectedAttempt;
    public DomainEvent? Latest { get; private set; }
    internal WorkDigestReplayCut ReplayCut { get; } = new();
    public static Uuid IdFor(Uuid tenantId, Uuid memberId, DateOnly weekStarting) =>
        WeeklyWorkDigestRules.IdFor(tenantId, memberId, weekStarting);
    public static string DeliveryKeyFor(Uuid digestId, int attemptNumber) =>
        WeeklyWorkDigestRules.DeliveryKeyFor(digestId, attemptNumber);

    internal WeeklyWorkDigestRules Rules()
    {
        var rules = new WeeklyWorkDigestRules(_tenant, Id);
        if (Header is { } header)
            rules.Restore(header, _selected, _latest);
        return rules;
    }
    Result Change(Func<WeeklyWorkDigestRules, Result> operation)
    {
        if (!ReplayCut.Allows(this))
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The exact weekly digest source cut is not finalized; retry.", true));
        var rules = Rules();
        var result = operation(rules);
        if (result.IsSuccess && rules.PendingEvents.Count > 0)
            RaiseEvent(rules.PendingEvents.Single());
        return result;
    }
    public Result Schedule(Uuid memberId, DateOnly weekStarting, string key, ActorReference by, DateTimeOffset at) =>
        Change(rules => rules.Schedule(memberId, weekStarting, key, by, at));
    internal Result<WeeklyDigestPreparation> Prepare(WeeklyDigestMutationContent change)
    {
        if (!ReplayCut.Allows(this))
            return Result<WeeklyDigestPreparation>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The exact weekly source cut is not finalized; retry.", true));
        if (Header is null || change.Before != Header || change.SelectedBefore != SelectedAttempt ||
            change.LatestBefore != LatestAttempt || WeeklyDigestNative.Attempt(change) != SelectedAttemptNumber)
            return Result<WeeklyDigestPreparation>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The weekly mutation differs from its exact current/selected authority."));
        var rules = Rules();
        var evaluated = WeeklyDigestNative.Evaluate(rules, change);
        if (!evaluated.IsSuccess)
            return Result<WeeklyDigestPreparation>.Failure(evaluated.Error!);
        var prepared = change with { NoChange = rules.PendingEvents.Count == 0 };
        return Result<WeeklyDigestPreparation>.Success(new WeeklyDigestPreparation(Version, CommittedStreamPosition, prepared));
    }
    internal Result Append(WeeklyDigestPreparation prepared, OperationProvenance operation,
        ImmutableContentRef change, ImmutableContentRef body, ImmutableContentRef first, ImmutableContentRef result)
    {
        if (!ReplayCut.Allows(this) || Version != prepared.NativeRevision || CommittedStreamPosition != prepared.PhysicalPosition)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The weekly source changed while its receiver was prepared.", true));
        var checkedPreparation = Prepare(prepared.Change);
        if (!checkedPreparation.IsSuccess)
            return Result.Failure(checkedPreparation.Error!);
        if (checkedPreparation.Value != prepared || Acceptance.SelectedLogicalId != operation.LogicalId)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict, "The weekly receipt differs from its selected command and exact preparation."));
        var fact = WeeklyDigestNative.Fact(prepared.Change, operation, change, body, first, result);
        WeeklyDigestNative.Structural(this, fact, Revision);
        WeeklyDigestNative.VerifyPrepared(fact, prepared.Change);
        if (DomainEventPayload.Size(fact) > DomainEventPayload.MaximumBytes)
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "The weekly native receipt exceeds the business frame limit."));
        RaiseEvent(fact);
        return Result.Success;
    }
    void ApplyFact(DomainEvent fact)
    {
        var rules = Rules();
        if (fact is IWeeklyWorkDigestOperationFact native)
        {
            Acceptance.Observe(fact);
            if (native.NoChange)
                rules.AdvanceReceiptRevision(native.Revision);
            else
                rules.Replay(fact);
        }
        else
            rules.Replay(fact);
        var view = rules.Read();
        Header = new WeeklyWorkDigestHeader(view.MemberId, view.WeekStarting, view.ScheduleKey, view.ScheduledAt,
            view.ScheduledBy, view.Status, view.Revision, view.SuppressionReason);
        _latest = view.DeliveryAttempts.Count == 0 ? null : view.DeliveryAttempts[^1];
        if (_selectedAttempt > 0 && view.DeliveryAttempts.FirstOrDefault(item => item.Number == _selectedAttempt) is { } selected)
            _selected = selected;
        Latest = fact;
        ReplayCut.Observe(fact);
    }
}
