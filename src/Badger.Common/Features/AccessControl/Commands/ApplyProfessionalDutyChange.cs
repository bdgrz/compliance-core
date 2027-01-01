using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.AccessControl.Commands;

/// <summary>
///     Records or revokes the designation once the assertion claim exists. Matches the accepted change and the
///     monotonic predecessor signed authority revision; signed validity is checked at the frozen decision instant.
/// </summary>
[Discriminator("bdgrz.firm-professional-duty-designation.apply-change", 1)]
public sealed record ApplyProfessionalDutyChange(Uuid CommandId, NativeFactReference Source,
    EventStreamAddress Target, Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent,
    Uuid DesignationId, Uuid AssertionId, NativeFactReference? StaffEligibilityUse)
    : IRequest<ReceiverOutcome>, IProfessionalDutyChangeReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
