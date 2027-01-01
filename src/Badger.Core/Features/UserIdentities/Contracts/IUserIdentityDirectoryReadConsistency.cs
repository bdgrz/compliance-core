using Cntryl.Portia;
namespace Badger.Features.UserIdentities.Contracts;

public interface IUserIdentityDirectoryReadConsistency
{
    ValueTask<Result> EnsureCaughtUpAsync(CancellationToken ct);
}
