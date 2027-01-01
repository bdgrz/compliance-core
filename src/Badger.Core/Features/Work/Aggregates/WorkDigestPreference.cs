using Badger.Execution.Persistence;
using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.History;
using Badger.Features.Work.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Authorizers;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Events;
namespace Badger.Features.Work.Aggregates;

/// <summary>
///     One member's weekly email digest preference. Members are subscribed until they opt out; the
///     preference never affects in-app reminders.
/// </summary>
public sealed class WorkDigestPreference : Aggregate
{
    readonly Uuid _tenantId;
    bool _emailDigestEnabled = true;
    DateTimeOffset? _changedAt;
    string _timeZoneId = "UTC";
    bool _emitting;
    internal NativeAcceptance Acceptance { get; }
    internal WorkPreferenceReplayCut ReplayCut { get; } = new();
    internal Uuid TenantId => _tenantId;

    public WorkDigestPreference(Uuid tenantId, Uuid memberId, Uuid commandId = default)
        : base(memberId, new EventStreamAddress(tenantId.ToString(), "work-digest-preferences",
            memberId.ToString()))
    {
        _tenantId = tenantId;
        Acceptance = new NativeAcceptance(commandId);
        On<WorkDigestPreferenceRecorded>(fact =>
        {

            var expected = Decide(Read(), fact.EmailDigestEnabled, fact.AuthoredTimeZoneId, fact.Operation.AcceptedAt);

            Acceptance.Observe(fact);
            (_emailDigestEnabled, _changedAt, _timeZoneId) = (expected.EmailDigestEnabled, expected.ChangedAt, expected.TimeZoneId);
        });
        On<WorkDigestPreferenceChanged>(ev =>
        {
            _emailDigestEnabled = ev.EmailDigestEnabled;
            _changedAt = ev.ChangedAt;
            _timeZoneId = WorkDigestSchedule.NormalizeTimeZoneId(ev.TimeZoneId);
        });
    }

    public WorkDigestPreferenceView Read() => new(_emailDigestEnabled, _changedAt)
    {
        TimeZoneId = _timeZoneId,
    };

    internal static WorkDigestPreferenceView Decide(WorkDigestPreferenceView before, bool enabled, string? zone, DateTimeOffset at)
    {
        var normalized = zone is null ? before.TimeZoneId : WorkDigestSchedule.NormalizeTimeZoneId(zone);
        return before.EmailDigestEnabled == enabled && before.TimeZoneId == normalized ? before
            : new WorkDigestPreferenceView(enabled, at) { TimeZoneId = normalized };
    }

    internal Result Record(WorkDigestPreferenceRecorded fact, ulong preparedVersion, ulong preparedPosition)
    {
        var verified = ReplayCut.Require(this);
        if (!verified.IsSuccess)
            return verified;
        if (Version != preparedVersion || CommittedStreamPosition != preparedPosition ||
            Acceptance.SelectedLogicalId != fact.Operation.LogicalId || Acceptance.SelectedFact is not null ||
            !NativeOwnerHistory.IsOwnRoot(this, fact.Operation, nameof(SetWorkDigestPreference), null) ||
            fact.FirstResponse is null || fact.OperationResult is null)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict, "Reload the exact current preference cut.", true));
        if (DomainEventPayload.Size(fact) > DomainEventPayload.MaximumBytes)
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "The complete preference receipt exceeds the native fact payload budget."));
        _emitting = true;
        try
        { RaiseEvent(fact); }
        finally { _emitting = false; }
        return Result.Success;
    }

    protected override void Apply(DomainEvent ev)
    {
        base.Apply(ev);
        ReplayCut.Observe(ev, _emitting);
    }

    /// <summary>Records a change; setting the current value again records nothing.</summary>
    public void Set(bool emailDigestEnabled, ActorReference actor, DateTimeOffset at)
        => Set(emailDigestEnabled, null, actor, at);

    /// <summary>Records the email preference and optional member-local scheduling zone.</summary>
    public void Set(bool emailDigestEnabled, string? timeZoneId, ActorReference actor,
        DateTimeOffset at)
    {
        var resolvedTimeZoneId = timeZoneId is null
            ? _timeZoneId
            : WorkDigestSchedule.NormalizeTimeZoneId(timeZoneId);
        if (timeZoneId is not null && !WorkDigestSchedule.IsValidTimeZone(timeZoneId))
            throw new ArgumentException("The time zone is invalid.", nameof(timeZoneId));
        if (emailDigestEnabled == _emailDigestEnabled && resolvedTimeZoneId == _timeZoneId)
            return;
        RaiseEvent(new WorkDigestPreferenceChanged(_tenantId, Id, emailDigestEnabled, actor, at)
        {
            TimeZoneId = resolvedTimeZoneId,
        });
    }
}
