using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Contracts;
using Badger.Features.SourceUse.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.SourceUse.History;

/// <summary>Transient full-history validation; never retained by the returned owner or a singleton cache.</summary>
sealed class SourceUseHistoryValidation(EventStreamAddress owner)
{
    public Dictionary<SourceUseSlot, SourceUseEntry> Entries { get; } = [];
    public Dictionary<SourceUseSlot, SourceUseEntry> Active { get; } = [];
    public ulong Generation { get; private set; }
    public string Digest { get; private set; } = SourceUseHistoryDigest.Empty;

    public void ObserveOwnerFact(DomainEvent fact) => Digest = SourceUseHistoryDigest.Append(Digest, fact);

    public void Observe(SourceUsePurpose purpose, bool granted, ISourceUseFact fact)
    {
        var slot = SourceUseSlot.Of(owner, purpose, fact);
        if (granted)
        {
            if (Entries.ContainsKey(slot))
                throw new InvalidOperationException("A source use is granted at most once and never after its fence.");
            Generation = checked(Generation + 1);
            var entry = new SourceUseEntry(Generation, (DomainEvent)fact, null);
            Entries.Add(slot, entry);
            Active.Add(slot, entry);
            return;
        }
        if (Entries.TryGetValue(slot, out var previous) && previous.IsSettled)
            throw new InvalidOperationException("A source use is settled at most once.");
        Entries[slot] = previous is null
            ? new SourceUseEntry(0, null, (DomainEvent)fact)
            : previous with { SettleFact = (DomainEvent)fact };
        Active.Remove(slot);
    }

    public static bool Same(SourceUseEntry actual, SourceUseEntry expected) =>
        actual.ReservationGeneration == expected.ReservationGeneration &&
        SameFact(actual.GrantFact, expected.GrantFact) && SameFact(actual.SettleFact, expected.SettleFact);

    static bool SameFact(DomainEvent? actual, DomainEvent? expected) => actual is null ? expected is null
        : expected is not null && actual.GetType() == expected.GetType() && actual.Equals(expected) &&
            actual.Metadata == expected.Metadata;
}
