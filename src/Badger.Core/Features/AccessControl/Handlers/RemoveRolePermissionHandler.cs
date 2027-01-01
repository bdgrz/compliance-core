using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.AccessControl.Handlers;

public sealed class RemoveRolePermissionHandler(IAggregateExecutor executor)
    : IRequestHandler<RemoveRolePermission>
{
    public ValueTask<Result> HandleAsync(IRequestContext<RemoveRolePermission> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.TenantId == Uuid.Empty || request.RoleId == Uuid.Empty || string.IsNullOrWhiteSpace(request.Permission))
            return ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A tenant, role and permission are required.")));
        var permission = Permissions.Normalize(request.Permission);
        if (request.RoleId == BuiltInRbac.TenantAdministrationRoleId(request.TenantId) &&
            permission is RbacPermissions.TenantAccess or RbacPermissions.TenantRbacManage)
            return ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The Tenant Administration role keeps tenant access and RBAC management.")));
        return executor.ExecuteAsync(
            new RolePermission(request.TenantId, request.RoleId, permission, request.OperationId),
            assignment => AggregateOutcome.CommitOnSuccess(assignment.Remove(request.OperationId, request.ExpectedRevision,
                RbacOperationActor.From(context.Actor))), context, ct);
    }
}
