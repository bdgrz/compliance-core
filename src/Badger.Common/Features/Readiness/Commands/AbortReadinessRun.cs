using Cntryl.Portia;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Readiness.Contracts;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.Readiness.Commands;

/// <summary>
///     Ends the exact pending run that can never be computed and releases its adoption generation.
///     <paramref name="Source" /> is the admission that reserved <paramref name="Generation" />.
/// </summary>
[Discriminator("bdgrz.program-readiness.abort-run", 1)]
public sealed record AbortReadinessRun(Uuid CommandId, NativeFactReference Source, EventStreamAddress Target,
    Uuid OperationId, long Generation, ImmutableContentRef Intent, Uuid ProgramId, string Reason)
    : IRequest<ReceiverOutcome>, IReadinessReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
