using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Rules;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Models;
using Badger.Features.Work.Queries;
using Badger.Features.Work.Readers;
using Badger.Features.Operations.Models;
namespace Badger.Features.Work.Handlers;

/// <summary>
///     Lists one scope of the actor's work in M0-D15 order: due date (undated last), materiality,
///     creation, then work-item ID. Counts are computed from the same items at the same read.
/// </summary>
public sealed class ListWorkHandler(WorkQueueReader queue) : IRequestHandler<ListWork, WorkQueueView>
{
    public const int MaximumSearchLength = 200;

    public const string Mine = "mine";
    public const string Team = "team";
    public const string Unassigned = "unassigned";
    public const string Escalated = "escalated";
    public const string All = "all";

    public async ValueTask<Result<WorkQueueView>> HandleAsync(IRequestContext<ListWork> context,
        CancellationToken ct)
    {
        var request = context.Request;
        var scope = request.Scope ?? Mine;
        if (scope is not (Mine or Team or Unassigned or Escalated or All))
            return Result<WorkQueueView>.Failure(new RequestError(RequestErrorKind.Validation,
                "The scope must be mine, team, unassigned, escalated, or all."));
        if (request.HorizonDays is < 0 or > ControlCadenceSchedule.MaximumDueWithinDays)
            return Result<WorkQueueView>.Failure(new RequestError(RequestErrorKind.Validation,
                "The horizon must be between 0 and 365 days."));
        if (request.Search is { Length: > MaximumSearchLength })
            return Result<WorkQueueView>.Failure(new RequestError(RequestErrorKind.Validation,
                "The search must be at most 200 characters."));
        var search = request.Search?.Trim();
        var actor = OperationsActor.From(context.Actor, request.TenantId);
        var read = await queue.ReadAsync(request.TenantId, request.ProgramId, actor,
            request.HorizonDays ?? WorkQueueReader.DefaultHorizonDays, ct).ConfigureAwait(false);
        if (!read.IsSuccess)
            return Result<WorkQueueView>.Failure(read.Error);
        var snapshot = read.Value;
        var items = snapshot.Entries.Where(entry => scope switch
            {
                Mine => entry.Item.AssigneeMemberId == actor.MemberId,
                Team => entry.ActorInTeam,
                Unassigned => entry.Item.AssigneeMemberId is null && entry.ActorEligible,
                Escalated => entry.Item.Escalated,
                _ => true,
            })
            .Select(static entry => entry.Item)
            .Where(item => string.IsNullOrEmpty(search) ||
                item.Summary.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                item.Reason.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                item.Kind.Contains(search, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        return Result<WorkQueueView>.Success(new WorkQueueView(scope, snapshot.Today,
            new WorkCountsView(items.Length, items.Count(static item => item.Overdue),
                items.Count(item => item.DueOn == snapshot.Today),
                items.Count(static item => item.Escalated)), items));
    }
}
