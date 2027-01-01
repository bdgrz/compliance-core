using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.NativeOperations.Services;

/// <summary>
/// Owner-side acceptance of one selected logical operation. Reducers hand every native fact to
/// <see cref="Observe"/>; at most one accepted fact may carry the selected logical id, a second one is stream
/// corruption. Decisions compare the full <see cref="AcceptedOperationBinding"/>, never a hash alone.
/// </summary>
public sealed class NativeAcceptance(Uuid selectedLogicalId, string? selectedCommandKind = null)
{
    DomainEvent? _selected;
    OperationProvenance? _provenance;

    /// <summary>The logical id this hydration was selected for; <see cref="Uuid.Empty"/> selects nothing.</summary>
    public Uuid SelectedLogicalId { get; } = selectedLogicalId;

    /// <summary>The accepted fact carrying the selected logical id, once observed.</summary>
    public DomainEvent? SelectedFact => _selected;

    /// <summary>The accepted operation carried by <see cref="SelectedFact"/>.</summary>
    public INativeOperationFact? SelectedOperation => _selected as INativeOperationFact;

    /// <summary>
    /// The command kind this hydration was selected for, or null when the logical id alone selects. Two commands may
    /// share one logical id on one owner when their kinds differ, so the selection is the pair.
    /// </summary>
    public string? SelectedCommandKind { get; } = selectedCommandKind;

    /// <summary>The provenance of <see cref="SelectedFact"/>, including facts that carry it without being native.</summary>
    public OperationProvenance? SelectedProvenance => _provenance;

    /// <summary>Records a native fact when it carries the selected logical id.</summary>
    public void Observe(DomainEvent fact)
    {
        ArgumentNullException.ThrowIfNull(fact);
        if (fact is not INativeOperationFact native)
            throw new ArgumentException("Only native operation facts take part in acceptance.", nameof(fact));
        Observe(fact, native.Operation);
    }

    /// <summary>
    /// Records a fact that carries operation provenance without being a native operation fact, such as an
    /// identity fact that is native only when a recovery caused it.
    /// </summary>
    public void Observe(DomainEvent fact, OperationProvenance operation)
    {
        ArgumentNullException.ThrowIfNull(fact);
        ArgumentNullException.ThrowIfNull(operation);
        if (SelectedLogicalId == Uuid.Empty || operation.LogicalId != SelectedLogicalId ||
            SelectedCommandKind is not null && !string.Equals(operation.CommandKind, SelectedCommandKind,
                StringComparison.Ordinal))
            return;
        if (_selected is not null)
            throw new InvalidOperationException(
                $"Logical operation {SelectedLogicalId} is accepted more than once on one owner stream.");
        _selected = fact;
        _provenance = operation;
    }

    /// <summary>Compares a candidate binding with the accepted fact for the selected logical id.</summary>
    public NativeAcceptanceDecision Decide(AcceptedOperationBinding candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        if (candidate.LogicalId != SelectedLogicalId)
            throw new ArgumentException("The candidate binding must name the selected logical id.", nameof(candidate));
        return _provenance is not { } accepted ? NativeAcceptanceDecision.None
            : AcceptedOperationBinding.Of(accepted) == candidate ? NativeAcceptanceDecision.Replayed
            : NativeAcceptanceDecision.Conflict;
    }
}
