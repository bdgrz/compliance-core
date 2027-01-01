using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.TechnologyInventory.Models;
namespace Badger.Features.TechnologyInventory.Commands;

/// <summary>Applies the accepted location change once the names it needs are claimed.</summary>
[Discriminator("bdgrz.location.apply-location-change", 1)]
public sealed record ApplyLocationChange(Uuid CommandId, ApplyLocationChangeSourceProof Source, EventStreamAddress Target, Uuid OperationId,
    long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid RecordId) : INamedRecordReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
