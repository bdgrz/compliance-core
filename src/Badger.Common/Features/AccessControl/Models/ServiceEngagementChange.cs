using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.PolicyDistribution.Queries;
namespace Badger.Features.AccessControl.Models;

/// <summary>
///     The normalized, accepted business values of one lifecycle command, tagged by its stable command kind. It holds
///     only what that command changed plus the directory staff snapshot it relied on, never history or children.
/// </summary>
public sealed record ServiceEngagementChange(string Kind, ServiceEngagementDraftContent? Content,
    FirmStaffMemberView? Staff, Uuid? StaffMemberId, string? Reason, ActorReference Actor, DateTimeOffset RecordedAt);
