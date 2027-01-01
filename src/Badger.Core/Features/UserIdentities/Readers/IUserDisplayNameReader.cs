using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.UserIdentities.Readers;

/// <summary>Current presentation from authenticated provider facts; not an authorization source.</summary>
public interface IUserDisplayNameReader
{
    ValueTask<string?> ReadAsync(Uuid userId, CancellationToken ct = default);
}
