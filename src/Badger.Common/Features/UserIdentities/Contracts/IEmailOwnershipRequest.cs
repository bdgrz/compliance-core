using Cntryl.Portia;
namespace Badger.Features.UserIdentities.Contracts;

public interface IEmailOwnershipRequest : IRequestBase
{
    Uuid UserId { get; }
}
