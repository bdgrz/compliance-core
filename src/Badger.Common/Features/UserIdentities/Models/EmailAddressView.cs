using Cntryl.Portia;
namespace Badger.Features.UserIdentities.Models;

public sealed record EmailAddressView(Uuid UserId, string EmailAddress, bool Verified);
