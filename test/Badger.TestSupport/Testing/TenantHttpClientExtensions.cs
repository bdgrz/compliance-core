using Cntryl.Portia;

namespace Badger.Tests.Testing;

static class TenantHttpClientExtensions
{
    public static TenantHttpClient ForTenant(this HttpClient client, Uuid tenantId) => new(client, tenantId.ToString());

    public static TenantHttpClient ForTenant(this HttpClient client, string tenantId) => new(client, tenantId);
}
