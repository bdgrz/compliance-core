using Cntryl.Portia;
using Badger.Features.Providers.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Providers.Commands;

/// <summary>
///     Cancels the exact pending review after an authoritative permanent proof mismatch, before the irreversible
///     recording. A recorded review recovers forward; there is no public actor or intent replacement.
/// </summary>
[Discriminator("bdgrz.provider-assurance-review.abort-provider-review", 1)]
public sealed record AbortProviderReview(Uuid CommandId, EventStreamAddress Target, Uuid OperationId, long Generation,
    long? ExpectedRevision, ImmutableContentRef FailureProof) : IRequest<ReceiverOutcome>, IIdentifiedRequest,
    IProviderAssuranceReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
