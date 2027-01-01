using Cntryl.Portia;
namespace Badger.Features.AccessControl.Models;

public sealed record EngagementActualAssignmentView(Uuid StaffMemberId, Uuid UserId, string Practice,
    long DirectoryStaffRevision, DateTimeOffset DirectoryStaffRecordedAt, bool IsCurrent, ActorReference Actor,
    DateTimeOffset AssignedAt, DateOnly EffectiveFrom = default);
