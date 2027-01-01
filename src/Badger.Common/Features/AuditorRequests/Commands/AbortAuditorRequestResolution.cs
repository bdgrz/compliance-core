using Cntryl.Portia;
using Badger.Features.AuditorRequests.Contracts;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.AuditorRequests.Commands;

/// <summary>
///     Cancels the exact pending resolution when a permanent proof mismatch makes it impossible and no final decision
///     was made. The cancellation fences a delayed <see cref="CompleteAuditorRequestResolution" /> atomically; a
///     resolution that already resolved the request recovers forward and is not canceled.
/// </summary>
[Discriminator("bdgrz.auditor-request.abort-resolution", 1)]
public sealed record AbortAuditorRequestResolution(Uuid CommandId, Uuid OperationId, EventStreamAddress Target,
    long Generation, long ExpectedRevision, ImmutableContentRef FailureProof)
    : IRequest<ReceiverOutcome>, IAuditorRequestReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
