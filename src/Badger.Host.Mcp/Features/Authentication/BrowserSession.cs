using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Events;
namespace Badger.Features.Authentication;

sealed record BrowserSession(string Id, string? EmailAddress, bool EmailAddressVerified);
