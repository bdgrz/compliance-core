using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Applications.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Applications.Commands;

/// <summary>
///     Releases the source claim of a batch from its exact terminal fact (committed, canceled or failed). A release
///     before any claim fences the batch so a delayed claim is refused.
/// </summary>
[Discriminator("bdgrz.application_import_source.release", 1)]
public sealed record ReleaseApplicationImportSource(Uuid CommandId, NativeFactReference Source,
    EventStreamAddress Target, Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent,
    Uuid BatchId)
    : IRequest<ReceiverOutcome>, IApplicationImportReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
