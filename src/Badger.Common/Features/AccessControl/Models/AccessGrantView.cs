using Cntryl.Portia;
namespace Badger.Features.AccessControl.Models;

public sealed record AccessGrantView(
    Uuid TenantId,
    Uuid GrantId,
    AccessGrantTerms Terms,
    ActorReference? RevokedBy,
    DateTimeOffset? RevokedAt);
