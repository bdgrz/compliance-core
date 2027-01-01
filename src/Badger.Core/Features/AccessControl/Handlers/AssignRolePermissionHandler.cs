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

public sealed class AssignRolePermissionHandler(IAggregateExecutor executor)
    : IRequestHandler<AssignRolePermission>
{
    public ValueTask<Result> HandleAsync(IRequestContext<AssignRolePermission> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.TenantId == Uuid.Empty || request.RoleId == Uuid.Empty || string.IsNullOrWhiteSpace(request.Permission))
            return ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A tenant, role and permission are required.")));
        return executor.ExecuteAsync(
            new RolePermission(request.TenantId, request.RoleId, request.Permission, request.OperationId),
            assignment => AggregateOutcome.CommitOnSuccess(assignment.Assign(request.OperationId, request.ExpectedRevision,
                RbacOperationActor.From(context.Actor), builtInSetup: RequestActor.IsSystem(context.Actor))), context, ct);
    }
}
