using Cntryl.Portia;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.UserIdentities.Readers;

public interface IEmailAddressDirectoryReader
{
    ValueTask<EmailAddressView?> GetAsync(string emailAddress, CancellationToken ct = default);
    ValueTask<Page<EmailAddressView>> ListAsync(Uuid userId, int? limit, string? cursor,
        CancellationToken ct = default);
}
