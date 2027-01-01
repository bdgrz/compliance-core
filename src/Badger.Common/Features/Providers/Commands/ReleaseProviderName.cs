using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Models;
namespace Badger.Features.Providers.Commands;

/// <summary>Releases the provider name claim the record's proven fact no longer needs.</summary>
[Discriminator("bdgrz.provider-name-claim.release-provider-name", 1)]
public sealed record ReleaseProviderName(Uuid CommandId, ReleaseProviderNameSourceProof Source, EventStreamAddress Target,
    Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid RecordId,
    string NormalizedName) : INamedRecordReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
