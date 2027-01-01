using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.UserIdentities.Contracts;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.UserIdentities.Queries;

[Discriminator("bdgrz.email-address.list", 1)]
public sealed record ListEmailAddresses(Uuid UserId, int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<EmailAddressView>>, IEmailOwnershipRequest, ICallable;
