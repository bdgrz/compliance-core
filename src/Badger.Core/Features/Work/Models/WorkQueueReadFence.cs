using Cntryl.Portia;
namespace Badger.Features.Work.Models;

public sealed record WorkQueueReadFence(IReadOnlyList<WorkItemProjectionFence> WorkItemProjections);

public sealed record WorkItemProjectionFence(string ProjectorName,
    ProjectionCheckpoint Checkpoint);
