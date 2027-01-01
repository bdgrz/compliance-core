using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.UserIdentities.Projections;

static class PlatformUserDirectorySchema
{
    public static readonly KvDirectory<PlatformUserDirectoryEntry, Uuid> Directory = new(
        "platform-users-by-id",
        ComplianceCoreJsonContext.Default.PlatformUserDirectoryEntry,
        static user => user.UserId,
        static userId => [userId.ToString()],
        []);
}
