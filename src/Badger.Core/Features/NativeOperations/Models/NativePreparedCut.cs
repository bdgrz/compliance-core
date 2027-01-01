using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.TechnologyInventory.Models;
namespace Badger.Features.NativeOperations.Models;

/// <summary>The exact committed owner prefix against which immutable command preparation ran.</summary>
sealed record NativePreparedCut(EventStreamAddress Owner, Uuid AggregateId, ulong NativeVersion,
    ulong PhysicalPosition, string PayloadSha256, string MetadataSha256)
{
    public static NativePreparedCut Of(Aggregate owner, string payload, string metadata) =>
        new(owner.Stream, owner.Id, owner.Version, owner.CommittedStreamPosition, payload, metadata);
}
