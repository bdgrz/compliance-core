using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Proofs.Models;
using Badger.Features.TechnologyInventory.Models;
namespace Badger.Features.TechnologyInventory.Commands;

/// <summary>Releases the location name claim the record's proven fact no longer needs.</summary>
[Discriminator("bdgrz.location-name-claim.release-location-name", 1)]
public sealed record ReleaseLocationName(Uuid CommandId, ReleaseLocationNameSourceProof Source, EventStreamAddress Target,
    Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid RecordId,
    string NormalizedName) : INamedRecordReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
