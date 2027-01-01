using Cntryl.Portia;
namespace Badger.Features.AccessControl.Models;

public sealed record FirmStaffMemberView(Uuid StaffMemberId, Uuid UserId, string Practice,
    string SourceReference, bool IsActive, long Revision, ActorReference Actor, DateTimeOffset RecordedAt);
