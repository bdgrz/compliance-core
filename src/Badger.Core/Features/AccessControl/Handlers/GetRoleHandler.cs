using Cntryl.Portia;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Queries;
using Badger.Features.AccessControl.Readers;
namespace Badger.Features.AccessControl.Handlers;

public sealed class GetRoleHandler(IRoleDirectoryReader directory) : IRequestHandler<GetRole, RoleView>
{
    public async ValueTask<Result<RoleView>> HandleAsync(IRequestContext<GetRole> context, CancellationToken ct)
    {
        var role = await directory.GetAsync(context.Request.TenantId, context.Request.RoleId, ct);
        return role is null
            ? Result<RoleView>.Failure(new RequestError(RequestErrorKind.NotFound, "The role was not found."))
            : Result<RoleView>.Success(role);
    }
}
