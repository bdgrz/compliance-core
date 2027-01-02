using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Badger.Tests.Testing;

namespace Badger.Tests.E2E;

/// <summary>Sends platform lifecycle decisions against the tenant revision the operator last read.</summary>
static class TenantLifecycleRequests
{
    public static async Task<HttpResponseMessage> SuspendAsync(HttpClient platformOperator, Uuid tenantId)
    {
        using var tenant = await platformOperator.GetAsync($"/v1/tenants/{tenantId}");
        Assert.Equal(HttpStatusCode.OK, tenant.StatusCode);
        var view = await tenant.Content.ReadFromJsonAsync<JsonElement>();
        return await platformOperator.ForTenant(tenantId).PutAsJsonAsync($"/v1/suspensions/{Uuid.CreateVersion4()}",
            new { reason = "Payment is overdue.", expected_revision = view.GetProperty("revision").GetInt64() });
    }

    public static Task<HttpResponseMessage> ReactivateAsync(HttpClient platformOperator, Uuid tenantId) =>
        platformOperator.ForTenant(tenantId).DeleteAsync(
            $"/v1/suspensions?command_id={Uuid.CreateVersion4()}&reason=Payment%20was%20received.");
}
