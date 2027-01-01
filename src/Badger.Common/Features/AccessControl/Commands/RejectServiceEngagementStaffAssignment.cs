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
///     Rejects a pending positive staff assignment before the irreversible authorization, fencing it against late
///     delivery. The accepted engagement and every earlier permanent wall are retained; an authorized assignment
///     recovers forward and is never rejected.
/// </summary>
[Discriminator("bdgrz.service-engagement-independence.reject-service-engagement-staff-assignment", 1)]
public sealed record RejectServiceEngagementStaffAssignment(Uuid CommandId, Uuid OperationId,
    EventStreamAddress Target, long Generation, long ExpectedRevision, ImmutableContentRef FailureProof)
    : IRequest<ReceiverOutcome>, IEngagementAcceptanceReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
