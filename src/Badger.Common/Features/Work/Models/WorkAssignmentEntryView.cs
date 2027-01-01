using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Work.Models;

/// <summary>One attributed claim, assign, reassign, delegate, or escalate action.</summary>
public sealed record WorkAssignmentEntryView(long Revision, string Action,
    Uuid? AssigneeMemberId, Uuid? PreviousAssigneeMemberId, string? Reason, ActorReference By,
    DateTimeOffset At);
