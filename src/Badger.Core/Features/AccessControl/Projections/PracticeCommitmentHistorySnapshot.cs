using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceUse.Models;
namespace Badger.Features.AccessControl.Projections;

/// <summary>Verified complete permanent commitments and assignments, transient and uncapped.</summary>
public sealed class PracticeCommitmentHistorySnapshot
{
    readonly PracticeIndependenceCommitment _owner;
    readonly IReadOnlyDictionary<SourceUseSlot, PracticeIndependenceCommitted> _bySlot;

    internal PracticeCommitmentHistorySnapshot(PracticeIndependenceCommitment owner,
        IReadOnlyList<PracticeIndependenceCommitted> commitments,
        IReadOnlyDictionary<SourceUseSlot, PracticeIndependenceCommitted> bySlot)
    {
        _owner = owner;
        Commitments = commitments;
        _bySlot = bySlot;
    }

    public IReadOnlyList<PracticeIndependenceCommitted> Commitments { get; }
    public PracticeIndependenceCommitted? CommitmentOf(ReservationKey key) =>
        _bySlot.GetValueOrDefault(SourceUseSlot.Of(_owner.Stream, key));
    public IReadOnlyList<EngagementAssignment> Assignments() => Commitments.Select(committed =>
        _owner.Kind == PracticeSubjectKind.Staff
            ? new EngagementAssignment(_owner.TenantId, committed.EngagementId, _owner.SubjectId, Uuid.Empty,
                ServiceEngagementRules.PracticeOf(committed.Practice))
            : new EngagementAssignment(_owner.TenantId, committed.EngagementId, Uuid.Empty, _owner.SubjectId,
                ServiceEngagementRules.PracticeOf(committed.Practice))).ToArray();
}
