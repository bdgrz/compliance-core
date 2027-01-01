using Badger.Features.Work.Commands;
namespace Badger.Features.Work.Models;

/// <summary>A work item and its assignment history, oldest first.</summary>
public sealed record WorkItemDetailView(WorkQueueItemView Item,
    IReadOnlyList<WorkAssignmentEntryView> History);
