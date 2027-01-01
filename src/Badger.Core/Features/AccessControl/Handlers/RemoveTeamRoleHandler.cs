using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Features.AccessControl.Handlers;

public sealed class RemoveTeamRoleHandler(IAggregateExecutor executor) : IRequestHandler<RemoveTeamRole>
{
    public ValueTask<Result> HandleAsync(IRequestContext<RemoveTeamRole> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.TenantId == Uuid.Empty || request.TeamId == Uuid.Empty || request.RoleId == Uuid.Empty)
            return ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A tenant, team and role are required.")));
        if (request.TeamId == BuiltInRbac.AdministratorsTeamId(request.TenantId) &&
            request.RoleId == BuiltInRbac.TenantAdministrationRoleId(request.TenantId))
            return ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The Administrators team keeps the Tenant Administration role.")));
        return executor.ExecuteAsync(
            new TeamRole(request.TenantId, request.TeamId, request.RoleId, request.OperationId, request.Scope),
            assignment => AggregateOutcome.CommitOnSuccess(assignment.Remove(request.OperationId, request.ExpectedRevision,
                RbacOperationActor.From(context.Actor))), context, ct);
    }
}
