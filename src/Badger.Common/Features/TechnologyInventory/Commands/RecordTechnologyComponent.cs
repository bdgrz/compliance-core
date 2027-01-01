using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Models;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.TechnologyInventory.Contracts;
using Badger.Features.TechnologyInventory.Models;
namespace Badger.Features.TechnologyInventory.Commands;

/// <summary>
///     Records a governed technology component in the tenant's manual inventory. <paramref name="ComponentId" /> is the
///     stable identity of the component and the logical identity of the creation; an exact retry replays the original
///     answer even after later revisions. A cloud account component shares its system instance identity.
/// </summary>
[Discriminator("bdgrz.inventory.component.record", 1)]
public sealed record RecordTechnologyComponent(Uuid ComponentId, Uuid TenantId, string Category, string Name,
    Uuid OwnerPersonId, string? EnvironmentReference = null, string? LocationReference = null,
    Uuid? SystemInstanceId = null, int? EndpointCount = null, string? ManagementSource = null)
    : IRequest<TechnologyComponentRegistration>, ITechnologyInventoryWriteRequest, ICallable, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => ComponentId;
}
