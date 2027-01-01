using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.AccessControl.Commands;

/// <summary>
///     Registers one firm staff member. <paramref name="StaffMemberId" /> is the logical operation identity, so an exact
///     retry replays the original 202 acknowledgment. <paramref name="ExpectedRevision" /> is the revision of the new
///     staff record and must be zero.
/// </summary>
[Discriminator("bdgrz.firm-staff.register", 1)]
public sealed record RegisterFirmStaff(Uuid StaffMemberId, Uuid UserId, string Practice, string SourceReference,
    long ExpectedRevision)
    : IRequest<OperationAcceptedResponse>, IFirmStaffAdministrationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => StaffMemberId;
}
