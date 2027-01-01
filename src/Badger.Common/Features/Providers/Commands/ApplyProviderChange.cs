using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Events;
namespace Badger.Features.Providers.Commands;

/// <summary>Applies the accepted provider change once the names it needs are claimed.</summary>
[Discriminator("bdgrz.provider.apply-provider-change", 1)]
public sealed record ApplyProviderChange(Uuid CommandId, SourceFactProof<ProviderNameClaimed> Source, EventStreamAddress Target, Uuid OperationId,
    long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid RecordId) : INamedRecordReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
