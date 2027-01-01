using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.UserIdentities.Commands;

/// <summary>Continues with the authenticated OpenID Connect provider identity.</summary>
[Discriminator("bdgrz.oidc-provider.continue", 1)]
public sealed record ContinueWithOidcProvider : IRequest<AuthenticatedUserIdentity>, ICallable;
