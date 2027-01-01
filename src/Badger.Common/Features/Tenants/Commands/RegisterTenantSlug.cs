using Cntryl.Portia;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Models;
using Badger.Features.Tenants.Contracts;
namespace Badger.Features.Tenants.Commands;

/// <summary>
///     Claims a normalized slug for a tenant on the slug owner. <paramref name="CommandId" /> is the logical identity of the
///     operation; an exact retry replays the original acceptance and changed intent conflicts.
/// </summary>
[Discriminator("bdgrz.tenant-slug.register", 1)]
public sealed record RegisterTenantSlug(Uuid CommandId, Uuid TenantId, string Slug)
    : IRequest, ITenantLifecycleReactionRequest, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
