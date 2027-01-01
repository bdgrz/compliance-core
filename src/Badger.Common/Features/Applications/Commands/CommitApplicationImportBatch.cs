using Cntryl.Portia;
using Badger.Features.Applications.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Applications.Commands;

/// <summary>
///     The one publication gate of a batch: it publishes every target together once the manifest carries a native
///     proof for every frozen row and the batch is not canceled.
/// </summary>
[Discriminator("bdgrz.application_import.commit", 1)]
public sealed record CommitApplicationImportBatch(Uuid CommandId, NativeFactReference Source,
    EventStreamAddress Target, Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent,
    Uuid BatchId, ImmutableContentRef TargetProofManifest)
    : IRequest<ReceiverOutcome>, IApplicationImportReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
