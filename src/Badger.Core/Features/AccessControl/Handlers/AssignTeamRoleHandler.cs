using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
namespace Badger.Features.AccessControl.Handlers;

public sealed class AssignTeamRoleHandler(IAggregateExecutor executor) : IRequestHandler<AssignTeamRole>
{
    public ValueTask<Result> HandleAsync(IRequestContext<AssignTeamRole> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.TenantId == Uuid.Empty || request.TeamId == Uuid.Empty || request.RoleId == Uuid.Empty)
            return ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A tenant, team and role are required.")));
        return executor.ExecuteAsync(
            new TeamRole(request.TenantId, request.TeamId, request.RoleId, request.OperationId, request.Scope),
            assignment => AggregateOutcome.CommitOnSuccess(assignment.Assign(request.OperationId, request.ExpectedRevision,
                RbacOperationActor.From(context.Actor))), context, ct);
    }
}
