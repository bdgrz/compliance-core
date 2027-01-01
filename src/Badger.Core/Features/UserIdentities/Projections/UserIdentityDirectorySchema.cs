using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Operations.History;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.UserIdentities.Projections;

static class UserIdentityDirectorySchema
{
    public static readonly KvDirectoryIndex<UserIdentityDirectoryEntry> ByUser = new(
        "by_user", 1, static identity => identity.IsRevoked
            ? []
            : [identity.UserId.ToString(), identity.UserIdentityId.ToString()]);

    public static readonly KvDirectory<UserIdentityDirectoryEntry, Uuid> Directory = new(
        "user-identities",
        ComplianceCoreJsonContext.Default.UserIdentityDirectoryEntry,
        static identity => identity.UserIdentityId,
        static identityId => [identityId.ToString()],
        [ByUser]);

    public static readonly KvDirectory<UserIdentityDirectoryRevision, string> Revisions = new(
        "user-identity-directory-revisions",
        ComplianceCoreJsonContext.Default.UserIdentityDirectoryRevision,
        static revision => revision.Id,
        static id => [id], []);
}
