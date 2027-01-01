using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Commands;

/// <summary>
///     Rejects a pending acceptance before the irreversible authorization, fencing it against late delivery. An
///     authorized acceptance recovers forward and is never rejected, and no permanent practice commitment exists
///     before the authorization.
/// </summary>
[Discriminator("bdgrz.service-engagement-independence.reject-service-engagement-acceptance", 1)]
public sealed record RejectServiceEngagementAcceptance(Uuid CommandId, Uuid OperationId, EventStreamAddress Target,
    long Generation, long ExpectedRevision, ImmutableContentRef FailureProof)
    : IRequest<ReceiverOutcome>, IEngagementAcceptanceReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
