using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Badger.Tests.E2E;

static class TenantRegistrationRequests
{
    public static async Task<JsonElement> RegisterAsync(HttpClient client, object body)
    {
        using var response = await client.PutAsJsonAsync($"/v1/tenants/{Uuid.CreateVersion4()}", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
}
