using Cntryl.Portia;
namespace Badger.Features.AccessControl.Models;

public sealed record HistoricalEngagementAssignmentView(Uuid ClientTenantId, Uuid EngagementId,
    Uuid FirmStaffMemberId, Uuid UserId, string Practice);
