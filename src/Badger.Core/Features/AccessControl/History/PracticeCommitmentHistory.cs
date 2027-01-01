using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Projections;
using Badger.Features.AccessControl.Readers;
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
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.History;
using Badger.Features.SourceUse.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessControl.History;

/// <summary>Verifies complete practice reservation/fence/commitment chronology at an exact hydrated cut.</summary>
public static class PracticeCommitmentHistory
{
    public static async Task<PracticeCommitmentHistorySnapshot> ReadAsync(IDomainEventReader events,
        PracticeIndependenceCommitment owner, CancellationToken ct = default)
    {
        var facts = await NativeOwnerHistory.ReadAsync<DomainEvent>(events, owner, ct).ConfigureAwait(false);
        var commitments = new Dictionary<SourceUseSlot, PracticeIndependenceCommitted>();
        var ordered = new List<PracticeIndependenceCommitted>();
        var uses = new SourceUseHistoryValidation(owner.Stream);
        var logical = new HashSet<Uuid>();
        var digest = FirmIndependenceReplayDigest.Empty;
        string? practice = null;
        long revision = 0;
        foreach (var fact in facts)
        {
            if (fact is not INativeOperationFact native || native.Operation.Owner != owner.Stream ||
                native.Operation.LogicalId == Uuid.Empty || !logical.Add(native.Operation.LogicalId))
                throw Invalid("A practice history contains another owner or repeated logical receiver operation.");
            digest = FirmIndependenceReplayDigest.Append(digest, fact);
            if (native.Operation.LogicalId == owner.Acceptance.SelectedLogicalId &&
                (owner.Acceptance.SelectedFact is not { } selected || selected.GetType() != fact.GetType() ||
                    !selected.Equals(fact) || selected.Metadata != fact.Metadata))
                throw Invalid("The selected practice receipt differs from its exact native payload and complete metadata.");
            uses.ObserveOwnerFact(fact);
            switch (fact)
            {
                case PracticeIndependenceReserved value:
                    if (value.Owner != owner.Stream || value.Revision != revision || value.EngagementId == Uuid.Empty ||
                        value.Practice is not (PracticeIndependenceCommitment.Advisory or PracticeIndependenceCommitment.Attest) ||
                        practice is not null && practice != value.Practice ||
                        uses.Active.Values.Select(entry => entry.GrantFact).OfType<PracticeIndependenceReserved>()
                            .Any(other => other.Practice != value.Practice))
                        throw Invalid("A reservation contradicts its exact subject, business revision or permanent/live practice.");
                    uses.Observe(SourceUsePurpose.ActualStaffAssignment, true, value);
                    break;
                case PracticeIndependenceCommitted value:
                    var slot = SourceUseSlot.Of(owner.Stream, SourceUsePurpose.ActualStaffAssignment, value.Operation, value.Generation);
                    if (value.Owner != owner.Stream || value.Revision != revision + 1 ||
                        !uses.Active.TryGetValue(slot, out var held) || held.GrantFact is not PracticeIndependenceReserved grant ||
                        value.Practice != grant.Practice || value.EngagementId != grant.EngagementId ||
                        practice is not null && practice != value.Practice || !SameRoot(value.Operation, grant.Operation) ||
                        !commitments.TryAdd(slot, value))
                        throw Invalid("A permanent commitment must follow its exact live full-key reservation once.");
                    practice = value.Practice;
                    revision++;
                    ordered.Add(value);
                    break;
                case PracticeIndependenceReservationSettled value:
                    if (value.Owner != owner.Stream || value.Revision != revision)
                        throw Invalid("A practice settlement belongs to its exact subject and current business revision.");
                    uses.Observe(SourceUsePurpose.ActualStaffAssignment, false, value);
                    break;
                default:
                    throw Invalid("The practice stream contains an unsupported native fact.");
            }
        }
        var live = commitments.Where(pair => uses.Active.ContainsKey(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value);
        if ((ulong)revision != owner.Revision || practice != owner.Practice || ordered.FirstOrDefault() != owner.FirstCommitment ||
            ordered.LastOrDefault() != owner.LatestCommitment || live.Count != owner.LiveCommitted.Count ||
            live.Any(pair => !owner.LiveCommitted.TryGetValue(pair.Key, out var value) || value != pair.Value) ||
            owner.SelectedReservation is { } key && owner.CommitmentOf(key) != commitments.GetValueOrDefault(SourceUseSlot.Of(owner.Stream, key)))
            throw Invalid("The complete practice prefix differs from its compact permanent/live/selected authority.");
        try
        {
            owner.Uses.Confirm(uses, owner.Version, owner.CommittedStreamPosition);
        }
        catch (InvalidOperationException error)
        {
            throw Invalid($"The exact practice source-use history cannot be verified: {error.Message}");
        }
        owner.ReplayCut.Confirm(owner, digest);
        return new PracticeCommitmentHistorySnapshot(owner, ordered, commitments);
    }

    static bool SameRoot(OperationProvenance terminal, OperationProvenance source) =>
        terminal.RootOperationId == source.RootOperationId && (terminal.FirstOwner ?? terminal.Owner) == (source.FirstOwner ?? source.Owner) &&
        terminal.Actor == source.Actor && terminal.Episode == source.Episode && terminal.OriginalExpectedRevision == source.OriginalExpectedRevision &&
        terminal.AuthoredIntentSha256 == source.AuthoredIntentSha256 && terminal.AffectedOwner == source.AffectedOwner &&
        terminal.ExpectedRevisionOwner == source.ExpectedRevisionOwner;
    static ImmutableContentIntegrityException Invalid(string message) => new(message);
}
