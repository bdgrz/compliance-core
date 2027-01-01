using Cntryl.Portia;
using Badger.Features.Exports.Commands;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Models;

/// <summary>One person's assignment to one client engagement.</summary>
public sealed record EngagementAssignment(
    Uuid ClientTenantId,
    Uuid EngagementId,
    Uuid FirmStaffMemberId,
    Uuid UserId,
    EngagementPractice Practice);
