using Badger.Tests.Testing;

namespace Badger.Tests.E2E;

static class E2ETenantHttpClientExtensions
{
    public static TenantHttpClient ForTenant(this HttpClient client, Guid tenantId) => new(client, tenantId.ToString());
}
