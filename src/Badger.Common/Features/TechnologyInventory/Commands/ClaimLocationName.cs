using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Commands;
using Badger.Features.TechnologyInventory.Events;
namespace Badger.Features.TechnologyInventory.Commands;

/// <summary>Acquires the location name claim a change needs, or re-pins the claim the record already holds.</summary>
[Discriminator("bdgrz.location-name-claim.claim-location-name", 1)]
public sealed record ClaimLocationName(Uuid CommandId, SourceFactProof<LocationChangeAccepted> Source, EventStreamAddress Target,
    Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid RecordId,
    string NormalizedName, string NameKind) : INamedRecordReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
