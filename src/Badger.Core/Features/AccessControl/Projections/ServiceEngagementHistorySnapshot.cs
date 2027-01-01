using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Controls.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Projections;

/// <summary>Verified transient chronology; the owner itself retains only current/live/selected authority.</summary>
public sealed record ServiceEngagementHistorySnapshot(
    ServiceEngagementIndependence Owner,
    IReadOnlyList<ServiceEngagementMutationRecorded> Changes,
    IReadOnlyList<ImmutableContentRef> AcceptanceHistory,
    IReadOnlyList<DirectoryIndependenceReevaluated> DirectoryReceipts,
    IReadOnlyDictionary<Uuid, EngagementAcceptanceRecord> Operations,
    IReadOnlyDictionary<Uuid, EngagementPersonalDecisionRecord> Decisions)
{
    public EngagementAcceptanceRecord? OperationOf(Uuid operationId) => Operations.GetValueOrDefault(operationId);
    public EngagementPersonalDecisionRecord? DecisionOf(Uuid decisionId) => Decisions.GetValueOrDefault(decisionId);
    public EngagementPersonalDecisionRecord? CurrentDecision(EngagementPersonalDecisionKind kind) =>
        Decisions.Values.Where(value => value.Materialized is not null && value.Admitted.Operation.CommandKind ==
            (kind == EngagementPersonalDecisionKind.ManagementAcknowledgement
                ? ServiceEngagementIndependence.ManagementKind : ServiceEngagementIndependence.PartnerKind))
            .MaxBy(value => value.Ordinal);
}
