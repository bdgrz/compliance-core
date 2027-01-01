using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Controls.Readers;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Testing;

/// <summary>Pure business-rule assertions; native persistence/replay is proved separately by ControlSeeds/ControlReader tests.</summary>
sealed class ControlRuleScenario
{
    readonly Uuid _tenant;
    readonly Uuid _id;
    readonly List<IControlMutationContent> _committed = [];
    IReadOnlyList<IControlMutationContent> _pending;
    public ControlRuleScenario(ControlRules source)
    {
        (_tenant, _id, Aggregate, _pending) = (source.TenantId, source.Id, source, source.PendingChanges.ToArray());
        _committed.AddRange(source.AppliedChanges.Take(source.AppliedChanges.Count - source.PendingChanges.Count));
    }
    public ControlRules Aggregate { get; private set; }
    public IReadOnlyList<IControlMutationContent> PendingEvents => _pending;
    public ulong CommittedEventCount => (ulong)_committed.Count;
    public ControlRuleScenario Given(IEnumerable<IControlMutationContent> changes)
    {
        _committed.AddRange(changes);
        _pending = [];
        Aggregate = Fold();
        return this;
    }
    public Result When(Func<ControlRules, AggregateOutcome> act)
    {
        Begin();
        var result = act(Aggregate);
        End(result.Disposition);
        return result.Result;
    }
    public Result<T> When<T>(Func<ControlRules, AggregateOutcome<T>> act)
    {
        Begin();
        var result = act(Aggregate);
        End(result.Disposition);
        return result.Result;
    }
    void Begin()
    {
        _committed.AddRange(_pending);
        _pending = [];
        Aggregate = Fold();
    }
    void End(AggregateDisposition disposition)
    {
        if (disposition == AggregateDisposition.Commit)
            _pending = Aggregate.PendingChanges.ToArray();
        else
            Aggregate = Fold();
    }
    ControlRules Fold()
    {
        var rules = new ControlRules(_tenant, _id);
        foreach (var change in _committed)
            rules.Apply(change);
        rules.ClearPendingChanges();
        return rules;
    }
}
