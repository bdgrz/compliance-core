using Cntryl.Portia;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Models;
using Badger.Features.Tenants.Contracts;
namespace Badger.Features.Tenants.Commands;

/// <summary>
///     Asks the tenant to surrender its confirmed slug. <paramref name="CommandId" /> is the logical identity of the
///     operation; an exact retry replays the original acceptance and changed intent conflicts.
/// </summary>
[Discriminator("bdgrz.tenant-slug-surrender.request", 1)]
public sealed record RequestTenantSlugSurrender(Uuid CommandId, Uuid TenantId, string Slug)
    : IRequest, IPlatformOperatorRequest, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
