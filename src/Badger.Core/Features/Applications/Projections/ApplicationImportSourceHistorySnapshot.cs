using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Aggregates;
using Badger.Features.Applications.Events;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Cntryl.Portia;
namespace Badger.Features.Applications.Projections;

/// <summary>Transient complete source slots and publication order, never retained by command authority.</summary>
public sealed class ApplicationImportSourceHistorySnapshot
{
    readonly Dictionary<Uuid, ApplicationImportSourceSlot> _slots;
    readonly EventStreamAddress _stream;
    readonly ulong _version;
    readonly ulong _position;
    readonly string _digest;

    internal ApplicationImportSourceHistorySnapshot(ApplicationImportSource source, IReadOnlyList<DomainEvent> facts,
        Dictionary<Uuid, ApplicationImportSourceSlot> slots, IReadOnlyList<ApplicationImportSourceSettled> published)
    {
        _slots = [with(slots)];
        (_stream, _version, _position, _digest) = (source.Stream, source.Version, source.CommittedStreamPosition, source.NativeCut.Digest);
        Facts = Array.AsReadOnly(facts.ToArray());
        Published = Array.AsReadOnly(published.ToArray());
    }
    public IReadOnlyList<DomainEvent> Facts { get; }
    public IReadOnlyList<ApplicationImportSourceSettled> Published { get; }
    public ApplicationImportSourceSlot? Find(Uuid batchId) => _slots.GetValueOrDefault(batchId);
    public bool Matches(ApplicationImportSource source) => _stream == source.Stream && _version == source.Version &&
        _position == source.CommittedStreamPosition && _digest == source.NativeCut.Digest;
}
