using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Commands;

/// <summary>
///     Permanently claims the complete verified assertion tuple. A claim bound to a different change rejects the
///     pending change. For recording, the receiver requires the exact granted staff use, resolved from the staff
///     record; <see cref="StaffEligibilityUse" /> names it when the caller already holds it.
/// </summary>
[Discriminator("bdgrz.professional-assertion-identity-claim.claim", 1)]
public sealed record ClaimProfessionalAssertionIdentity(Uuid CommandId, NativeFactReference Source,
    EventStreamAddress Target, Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent,
    Uuid AssertionId, Uuid DesignationId, string AssertionSha256, NativeFactReference? StaffEligibilityUse)
    : IRequest<ReceiverOutcome>, IProfessionalDutyChangeReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
