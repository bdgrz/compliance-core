using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Work.Projections;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Readers;
namespace Badger.Features.Work.Services;

/// <summary>Resolves the one work item a command targets and records its accountability change.</summary>
static class WorkCommands
{
    /// <summary>Runs <paramref name="command" /> against the visible item, or returns not found.</summary>
    public static async ValueTask<Result<WorkItemDetailView>> RunAsync<TRequest>(
        WorkQueueReader queue, IRequestContext<TRequest> context, Uuid tenantId, Uuid programId,
        Uuid workItemId,
        Func<OperationsActor, WorkQueueSnapshot, WorkQueueEntry,
            ValueTask<Result<WorkItemDetailView>>> command, CancellationToken ct)
        where TRequest : IRequestBase
    {
        var actor = OperationsActor.From(context.Actor, tenantId);
        var found = await queue.FindAsync(tenantId, programId, actor, workItemId, ct)
            .ConfigureAwait(false);
        if (!found.IsSuccess)
            return Result<WorkItemDetailView>.Failure(found.Error!);
        var (snapshot, entry) = found.Value;
        return await command(actor, snapshot, entry).ConfigureAwait(false);
    }

    public static Result<WorkItemDetailView> Fail(RequestErrorKind kind, string message) =>
        Result<WorkItemDetailView>.Failure(new RequestError(kind, message));
}
