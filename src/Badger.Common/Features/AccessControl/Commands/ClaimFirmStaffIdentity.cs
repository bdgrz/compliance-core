using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Commands;

/// <summary>
///     Permanently binds a canonical user to the staff record whose registration was accepted. A claim owned by a
///     different staff record rejects the pending registration instead.
/// </summary>
[Discriminator("bdgrz.firm-staff-identity-claim.claim", 1)]
public sealed record ClaimFirmStaffIdentity(Uuid CommandId, NativeFactReference Source, EventStreamAddress Target,
    Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid StaffMemberId,
    Uuid UserId, string Practice) : IRequest<ReceiverOutcome>, IFirmStaffRegistrationReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
