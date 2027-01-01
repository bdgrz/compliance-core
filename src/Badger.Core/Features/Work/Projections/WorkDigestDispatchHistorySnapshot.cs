using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Rules;
using Badger.Features.Work.Models;
namespace Badger.Features.Work.Projections;

/// <summary>Explicit complete dispatch read composition; collections never belong to Aggregate command authority.</summary>
public sealed class WorkDigestDispatchHistorySnapshot
{
    readonly WorkDigestDispatchRules _rules;
    internal WorkDigestDispatchHistorySnapshot(IReadOnlyList<DomainEvent> facts, WorkDigestDispatchRules rules)
    {
        Facts = Array.AsReadOnly(facts.ToArray());
        _rules = rules;
    }
    public IReadOnlyList<DomainEvent> Facts { get; }
    public long Revision => Facts.Count;
    public WorkDigestDispatchStatusView Read(DateOnly week) => _rules.Read(week) with { Revision = Revision };
    public WorkDigestDispatchStatusView? FindPending() => _rules.FindPending() is { } pending ? pending with { Revision = Revision } : null;
    public WorkDigestDispatchStatusView? FindCurrentWindow(DateTimeOffset now) => _rules.FindCurrentWindow(now) is { } current ? current with { Revision = Revision } : null;
    public DateTimeOffset RetryDeadline(DateOnly week) => _rules.RetryDeadline(week);
}
