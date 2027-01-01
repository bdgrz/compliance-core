using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Services;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Models;
using Badger.Features.Work.Queries;
using Badger.Features.Work.Readers;
namespace Badger.Features.Work.Handlers;

/// <summary>Reads one work item the actor may see; completed or restricted work is not found.</summary>
public sealed class GetWorkItemHandler(WorkQueueReader queue)
    : IRequestHandler<GetWorkItem, WorkItemDetailView>
{
    public ValueTask<Result<WorkItemDetailView>> HandleAsync(
        IRequestContext<GetWorkItem> context, CancellationToken ct)
    {
        var request = context.Request;
        return WorkCommands.RunAsync(queue, context, request.TenantId, request.ProgramId,
            request.WorkItemId, static (_, _, entry) => ValueTask.FromResult(
                Result<WorkItemDetailView>.Success(new WorkItemDetailView(entry.Item,
                    entry.State.History))), ct);
    }
}
