using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Commands;
using Badger.Features.TechnologyInventory.Events;
namespace Badger.Features.TechnologyInventory.Commands;

/// <summary>Acquires the operational process name claim a change needs, or re-pins the claim the record already holds.</summary>
[Discriminator("bdgrz.operational-process-name-claim.claim-operational-process-name", 1)]
public sealed record ClaimOperationalProcessName(Uuid CommandId, SourceFactProof<OperationalProcessChangeAccepted> Source, EventStreamAddress Target,
    Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid RecordId,
    string NormalizedName, string NameKind) : INamedRecordReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
