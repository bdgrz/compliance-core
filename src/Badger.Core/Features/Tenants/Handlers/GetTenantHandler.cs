using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Queries;
using Badger.Features.Tenants.Readers;
namespace Badger.Features.Tenants.Handlers;

/// <summary>
///     Reads one tenant from the directory and stamps the tenant's current revision from its owner stream, so a
///     caller can expect exactly the revision it observed when it changes the slug.
/// </summary>
public sealed class GetTenantHandler(ITenantDirectoryReader directory, IAggregateReader reader)
    : IRequestHandler<GetTenant, TenantView>
{
    public async ValueTask<Result<TenantView>> HandleAsync(IRequestContext<GetTenant> context,
        CancellationToken ct)
    {
        var tenant = await directory.GetAsync(context.Request.TenantId, ct).ConfigureAwait(false);
        if (tenant is null)
            return Result<TenantView>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The tenant was not found."));
        var owner = await reader.HydrateAsync(new Tenant(context.Request.TenantId), ct).ConfigureAwait(false);
        return Result<TenantView>.Success(tenant with { Revision = owner.Revision });
    }
}
