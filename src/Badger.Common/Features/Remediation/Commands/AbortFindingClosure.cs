using Cntryl.Portia;
using Badger.Features.Remediation.Contracts;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.Remediation.Commands;

/// <summary>
///     Cancels the exact pending closure when a permanent proof mismatch makes it impossible and no final decision was
///     made. The cancellation fences a delayed <see cref="CompleteFindingClosure" /> atomically; a closure that already
///     closed the finding recovers forward and is not canceled.
/// </summary>
[Discriminator("bdgrz.finding.abort-closure", 1)]
public sealed record AbortFindingClosure(Uuid CommandId, Uuid OperationId, EventStreamAddress Target,
    long Generation, long ExpectedRevision, ImmutableContentRef FailureProof)
    : IRequest<ReceiverOutcome>, IFindingReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
