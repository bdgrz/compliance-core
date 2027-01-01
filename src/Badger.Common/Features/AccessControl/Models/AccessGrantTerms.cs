using Cntryl.Portia;
namespace Badger.Features.AccessControl.Models;

public sealed record AccessGrantTerms(
    AccessGrantPrincipal Principal,
    Uuid RoleId,
    AccessGrantScope Scope,
    AccessGrantSource Source,
    ActorReference GrantedBy,
    DateTimeOffset EffectiveFrom,
    DateTimeOffset? EffectiveUntil);
