using Badger.Features.Evidence.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Work.Aggregates;
namespace Badger.Features.Work.Projections;

/// <summary>Current native header joined with its complete verified external chronology.</summary>
public sealed record WorkAssignmentReadSnapshot(WorkItemAssignment Owner, WorkAssignmentState State,
    IReadOnlyList<WorkAssignmentChangeContent> Changes);
