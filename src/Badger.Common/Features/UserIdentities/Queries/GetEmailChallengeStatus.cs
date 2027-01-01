using Cntryl.Portia;
using Badger.Features.UserIdentities.Contracts;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.UserIdentities.Queries;

public sealed record GetEmailChallengeStatus(Uuid UserId, string EmailAddress)
    : IReadOnlyRequest, IRequest<EmailChallengeStatusView>, IEmailOwnershipRequest, ICallable;
