using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Work.Models;

/// <summary>One weekly digest's scalar current authority; complete attempts are external read history.</summary>
public sealed record WeeklyWorkDigestHeader(Uuid MemberId, DateOnly WeekStarting, string? ScheduleKey,
    DateTimeOffset? ScheduledAt, ActorReference? ScheduledBy, string Status, long Revision, string? SuppressionReason);
