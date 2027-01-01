using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.History;
using Badger.Features.Examinations.Projections;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Examinations.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Examinations.Readers;

/// <summary>Composes exact native and immutable engagement/baseline history without retaining it on an owner.</summary>
public sealed class ExaminationEngagementReader(IAggregateReader reader, IDomainEventReader events,
    IImmutableContentStore content)
{
    public ValueTask<ExaminationEngagementReadSnapshot> ReadAsync(Uuid tenant, Uuid program, Uuid examination,
        CancellationToken ct = default) => ReadAsync(tenant, program, examination, default, null, default, ct);

    internal async ValueTask<ExaminationEngagementReadSnapshot> ReadAsync(Uuid tenant, Uuid program, Uuid examination,
        Uuid selectedLogicalId, string? selectedCommandKind, Uuid selectedBaselineId, CancellationToken ct)
    {
        var owner = await reader.HydrateAsync(new ExaminationEngagement(tenant, program, examination,
            selectedLogicalId, selectedCommandKind, selectedBaselineId), ct).ConfigureAwait(false);
        var history = await ExaminationEngagementHistory.ReadAsync(events, owner, ct).ConfigureAwait(false);
        var rules = new ExaminationEngagementRules(tenant, program, examination);
        if (owner.Header is null || owner.Header.ProgramId != program)
            return new ExaminationEngagementReadSnapshot(owner, null, null, history, rules);
        foreach (var fact in history.Facts)
        {
            var state = await ExaminationEngagementContentReader.ReadAsync(content, fact, ct).ConfigureAwait(false);
            try
            {
                rules.Replay(ExaminationEngagementContentReader.RuleChange(fact, state));
            }
            catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
            {
                throw new ImmutableContentIntegrityException("The immutable engagement history violates its complete business rules: " + exception.Message);
            }
        }
        return new ExaminationEngagementReadSnapshot(owner, rules.Current, rules.Baseline, history, rules);
    }

    public async ValueTask<TypeIBaselineView?> ReadBaselineAsync(Uuid tenant, Uuid program, Uuid examination,
        Uuid baseline, CancellationToken ct = default)
    {
        var snapshot = await ReadAsync(tenant, program, examination, default, null, baseline, ct).ConfigureAwait(false);
        return snapshot.View is null ? null : snapshot.Rules.BaselineHistory.SingleOrDefault(item => item.TypeIBaselineId == baseline);
    }
}
