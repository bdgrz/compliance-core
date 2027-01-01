using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Work.Commands;
namespace Badger.Features.Work.Projections;

/// <summary>The actor's visible, ordered work as of one read, and whether they manage the program.</summary>
sealed record WorkQueueSnapshot(DateOnly Today, bool ActorManages,
    IReadOnlyList<WorkQueueEntry> Entries)
{
    public WorkQueueEntry? Find(Uuid workItemId) =>
        Entries.FirstOrDefault(entry => entry.Item.WorkItemId == workItemId);

    public static RequestError NotFound() =>
        new(RequestErrorKind.NotFound, "The work item was not found.");
}
