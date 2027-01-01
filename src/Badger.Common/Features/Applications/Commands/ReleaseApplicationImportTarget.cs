using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Applications.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Applications.Commands;

/// <summary>
///     Settles a target hold from the batch's exact terminal fact. A published batch promotes the frozen candidate
///     without a second content revision; a canceled or failed batch discards it. Fence and effect lineage stay.
/// </summary>
[Discriminator("bdgrz.declared_application.release_import_target", 1)]
public sealed record ReleaseApplicationImportTarget(Uuid CommandId, NativeFactReference Source,
    EventStreamAddress Target, Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent,
    Uuid BatchId, Uuid ApplicationId)
    : IRequest<ReceiverOutcome>, IApplicationImportReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
