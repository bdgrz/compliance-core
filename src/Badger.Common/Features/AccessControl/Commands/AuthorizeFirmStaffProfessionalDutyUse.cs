using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.MethodologyTemplates.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.SourceUse.Contracts;
namespace Badger.Features.AccessControl.Commands;

/// <summary>
///     Acquires the exact currently active canonical staff record for recording a designation. The staff record
///     refuses status changes while the use is held. <see cref="Source" /> is the accepted change fact; the receiver
///     verifies it by hydrating the designation owner.
/// </summary>
[Discriminator("bdgrz.firm-staff-record.authorize-professional-duty-use", 1)]
public sealed record AuthorizeFirmStaffProfessionalDutyUse(Uuid CommandId, NativeFactReference Source,
    EventStreamAddress Target, Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent,
    Uuid SourceOwnerId, Uuid SourceContentEventId, ulong ExpectedContentRevision, Uuid DesignationId)
    : ISourceUseAuthorization, IProfessionalDutyChangeReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
