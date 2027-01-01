using Cntryl.Portia;
using Badger.Features.UserIdentities.Contracts;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.UserIdentities.Queries;

[Discriminator("bdgrz.email-address.get", 1)]
public sealed record GetEmailAddress(Uuid UserId, string EmailAddress)
    : IReadOnlyRequest, IRequest<EmailAddressView>, IEmailOwnershipRequest, ICallable;
