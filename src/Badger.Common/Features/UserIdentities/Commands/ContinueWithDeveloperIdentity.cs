using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.UserIdentities.Commands;

/// <summary>Continues with a deterministic development identity derived from an email address.</summary>
[Discriminator("bdgrz.developer-identity.continue", 1)]
public sealed record ContinueWithDeveloperIdentity(string EmailAddress)
    : IRequest<AuthenticatedUserIdentity>, ICallable;
