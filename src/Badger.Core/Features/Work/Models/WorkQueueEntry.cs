using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.Work.Aggregates;
namespace Badger.Features.Work.Models;

/// <summary>One visible item with the actor's relationship to it.</summary>
sealed record WorkQueueEntry(WorkCandidate Candidate, WorkAssignmentState State,
    WorkAssignmentState LegacyState, WorkQueueItemView Item, bool ActorEligible, bool ActorInTeam, WorkItemAssignment? NativeOwner = null);
