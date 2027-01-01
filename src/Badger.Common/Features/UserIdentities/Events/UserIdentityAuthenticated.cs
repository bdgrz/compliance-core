using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.UserIdentities.Events;

/// <summary>Audits successful authentication through a registered provider identity.</summary>
[Discriminator("bdgrz.user-identity.authenticated", 1)]
public sealed record UserIdentityAuthenticated(
    Uuid UserId,
    string Provider,
    string Identifier) : DomainEvent;
