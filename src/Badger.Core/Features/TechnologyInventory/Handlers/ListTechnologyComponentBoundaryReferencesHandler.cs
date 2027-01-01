using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Readers;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.TechnologyInventory.Aggregates;
using Badger.Features.TechnologyInventory.Queries;
using Badger.Features.TechnologyInventory.Readers;
namespace Badger.Features.TechnologyInventory.Handlers;

public sealed class ListTechnologyComponentBoundaryReferencesHandler(
    IAggregateReader aggregates, IApplicationBoundaryReferenceDirectory directory,
    ApplicationBoundaryReferenceReadConsistency consistency)
    : IRequestHandler<ListTechnologyComponentBoundaryReferences,
        Page<ApplicationBoundaryReferenceView>>
{
    public async ValueTask<Result<Page<ApplicationBoundaryReferenceView>>> HandleAsync(
        IRequestContext<ListTechnologyComponentBoundaryReferences> context, CancellationToken ct)
    {
        var request = context.Request;
        if (InventoryBoundaryReferenceReader.RejectLimit(request.Limit, "technology component")
            is { } rejected)
            return rejected;
        var component = await aggregates.HydrateAsync(new TechnologyComponent(
            request.TenantId, request.ComponentId), ct).ConfigureAwait(false);
        return await InventoryBoundaryReferenceReader.ListAsync(component.IsCreated,
            "technology component", "component", request.TenantId, request.ComponentId,
            request.Limit, request.Cursor, directory, consistency, ct).ConfigureAwait(false);
    }
}
