using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Processes;
using Badger.Features.Exports.Commands;
using Badger.Features.Tenants.Readers;
namespace Badger.Features.AccessControl.Authorizers;

/// <summary>Requires the client's active member and ordinary manager grant; operators get no client authority.</summary>
sealed class IndependenceAdministrationAuthorizer(IPermissionAuthorizer permissions,
    ITenantActivity tenants, ITenantMembershipDirectoryReader memberships)
    : IRequestAuthorizer<IIndependenceAdministrationRequest>
{
    public ValueTask<Result> AuthorizeAsync(IRequestContext<IIndependenceAdministrationRequest> context,
        CancellationToken ct) => new RbacManagementAuthorizer(permissions, tenants, memberships)
        .AuthorizeTenantAsync(context.Actor, context.Request.TenantId, ct);
}
