using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.UserIdentities.Commands;

/// <summary>Links the authenticated OIDC identity to the current browser user.</summary>
[Discriminator("bdgrz.oidc-provider.link", 1)]
public sealed record LinkOidcProviderIdentity : IRequest<AuthenticatedUserIdentity>, ICallable;
