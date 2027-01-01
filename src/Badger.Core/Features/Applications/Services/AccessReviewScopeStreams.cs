using Cntryl.Portia;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.Applications.Services;

static class AccessReviewScopeStreams
{
    public const string Area = "system-instance-access-review-scopes";
    public const string ProjectorName = "AccessReviewScopeDirectoryV2";

    public static EventStreamPattern TenantPattern(Uuid tenantId) =>
        EventStreamPattern.ForPattern(tenantId.ToString(), Area);
}
