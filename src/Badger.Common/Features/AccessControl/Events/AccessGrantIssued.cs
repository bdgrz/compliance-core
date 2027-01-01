using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Events;

[Discriminator("bdgrz.access-grant.issued", 1)]
public sealed record AccessGrantIssued(Uuid TenantId, Uuid GrantId, AccessGrantTerms Terms,
    Uuid? MembershipEpisodeId = null) : DomainEvent;
