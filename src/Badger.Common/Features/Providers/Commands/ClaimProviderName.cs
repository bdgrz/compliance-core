using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Events;
using Badger.Features.TechnologyInventory.Commands;
namespace Badger.Features.Providers.Commands;

/// <summary>Acquires the provider name claim a change needs, or re-pins the claim the record already holds.</summary>
[Discriminator("bdgrz.provider-name-claim.claim-provider-name", 1)]
public sealed record ClaimProviderName(Uuid CommandId, SourceFactProof<ProviderChangeAccepted> Source, EventStreamAddress Target,
    Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid RecordId,
    string NormalizedName, string NameKind) : INamedRecordReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
