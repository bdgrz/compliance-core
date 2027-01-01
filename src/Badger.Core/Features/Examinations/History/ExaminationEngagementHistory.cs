using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Examinations.Contracts;
using Badger.Features.Examinations.Models;
using Badger.Features.Examinations.Projections;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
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
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Examinations.Events;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Examinations.History;

/// <summary>Verifies every actual source fact, including unselected history, at the exact hydrated cut.</summary>
public static class ExaminationEngagementHistory
{
    public static async Task<ExaminationEngagementHistorySnapshot> ReadAsync(IDomainEventReader events,
        ExaminationEngagement owner, CancellationToken ct = default)
    {
        var facts = await NativeOwnerHistory.ReadAsync<DomainEvent>(events, owner, ct).ConfigureAwait(false);
        var operations = new HashSet<(Uuid Id, string Kind)>();
        var baselines = new Dictionary<Uuid, ImmutableContentRef>();
        var digest = ExaminationEngagementReplayDigest.Empty;
        ExaminationEngagementHeader? header = null;
        ImmutableContentRef? current = null;
        ImmutableContentRef? initial = null;
        ImmutableContentRef? baseline = null;
        long revision = 0;
        foreach (var domainEvent in facts)
        {
            if (domainEvent is not IExaminationEngagementFact fact || fact.TenantId != owner.TenantId ||
                fact.SubjectId != owner.Id || fact.Revision != ++revision || fact.ProgramId == Uuid.Empty ||
                fact.Change.Schema != ExaminationEngagementState.Schema || fact.FirstResponse is null ||
                fact.OperationResult is null || fact.OccurredAt != fact.Operation.AcceptedAt ||
                fact.ActorMemberId != ExaminationEngagement.Member(fact.Operation) ||
                !owner.OwnRoot(fact.Operation, ExaminationEngagement.Kind(domainEvent), revision == 1 ? null : (ulong)(revision - 1)) ||
                !operations.Add((fact.Operation.LogicalId, fact.Operation.CommandKind)))
                throw Invalid("The native engagement history differs from its exact scope, root, actor or unique operation.");
            if (header is null)
            {
                if (domainEvent is not ExaminationEngagementOpened || fact.Operation.LogicalId != owner.Id ||
                    fact.EngagementType != "type_i" || fact.BoundaryId == Uuid.Empty ||
                    fact.BaselineId is not null || fact.BaselineRevision != 0)
                    throw Invalid("The native engagement history must begin at its own exact initial identity.");
                initial = fact.Change;
            }
            else if (domainEvent is ExaminationEngagementOpened || fact.ProgramId != header.ProgramId ||
                fact.EngagementType != header.EngagementType || fact.BoundaryId != header.BoundaryId ||
                domainEvent is ExaminationEngagementRevised && (header.BaselineId is not null ||
                    fact.BaselineId is not null || fact.BaselineRevision != 0) ||
                domainEvent is TypeIBaselineFrozen && (header.BaselineId is not null || fact.BaselineRevision != 1) ||
                domainEvent is TypeIBaselineAmended && (header.BaselineId is null ||
                    fact.BaselineRevision != header.BaselineRevision + 1))
                throw Invalid("The native engagement history has contradictory lifecycle or baseline lineage.");
            var frozen = domainEvent is TypeIBaselineFrozen or TypeIBaselineAmended;
            if (frozen)
            {
                if (fact.BaselineId is not { } id || id == Uuid.Empty || fact.Operation.LogicalId != id ||
                    !baselines.TryAdd(id, fact.Change))
                    throw Invalid("A baseline history must introduce one exact immutable baseline identity per root.");
                baseline = fact.Change;
            }
            header = new ExaminationEngagementHeader(fact.ProgramId, fact.EngagementType, fact.BoundaryId,
                frozen ? "baseline_frozen" : "draft", fact.Revision, fact.BaselineId, fact.BaselineRevision);
            current = fact.Change;
            if (fact.Operation.LogicalId == owner.Acceptance.SelectedLogicalId &&
                (owner.Acceptance.SelectedCommandKind is null || owner.Acceptance.SelectedCommandKind == fact.Operation.CommandKind) &&
                (owner.Acceptance.SelectedFact is not { } selected || !selected.Equals(domainEvent) || selected.Metadata != domainEvent.Metadata))
                throw Invalid("The selected acceptance differs from its exact raw payload and metadata.");
            digest = ExaminationEngagementReplayDigest.Append(digest, domainEvent);
        }
        if (header != owner.Header || current != owner.CurrentContent || initial != owner.InitialContent ||
            baseline != owner.BaselineContent || owner.Revision != revision || owner.SelectedBaselineId != Uuid.Empty &&
            owner.SelectedBaselineContent != baselines.GetValueOrDefault(owner.SelectedBaselineId))
            throw Invalid("The composed engagement history differs from the actual hydrated authority.");
        owner.ReplayCut.Confirm(owner, digest);
        ct.ThrowIfCancellationRequested();
        return new ExaminationEngagementHistorySnapshot(owner, facts, baselines);
    }
    static ImmutableContentIntegrityException Invalid(string message) => new(message);
}
