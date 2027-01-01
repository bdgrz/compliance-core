using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.UserIdentities.Events;

/// <summary>Audited provider display text admitted at the proven identity revision; never identity or authority.</summary>
[Discriminator("bdgrz.user-identity.profile-observed", 2)]
public sealed record UserIdentityProfileObserved(Uuid UserId, string? DisplayName,
    DateTimeOffset ObservedAt, IdentityRegistrationProof Source) : DomainEvent;
