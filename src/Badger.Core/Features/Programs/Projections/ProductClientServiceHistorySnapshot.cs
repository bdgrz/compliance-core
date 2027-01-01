using Cntryl.Portia;
using Badger.Features.Programs.Aggregates;
namespace Badger.Features.Programs.Projections;

public sealed record ProductClientServiceHistorySnapshot(ClientService Owner, IReadOnlyList<DomainEvent> Facts);
