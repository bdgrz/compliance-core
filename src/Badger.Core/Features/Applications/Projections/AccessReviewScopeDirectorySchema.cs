using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.Applications.Projections;

static class AccessReviewScopeDirectorySchema
{
    public static readonly KvDirectory<AccessReviewScopeRecord, Uuid> Scopes = new(
        "access_review_scopes", ComplianceCoreJsonContext.Default.AccessReviewScopeRecord,
        static scope => scope.SystemInstanceId, static id => [id.ToString()], []);
}
