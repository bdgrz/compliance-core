using System.Net.Http.Json;

namespace Badger.Tests.Testing;

/// <summary>Sends each request in one tenant's scope, which the API reads from the <c>Tenant-Id</c> header.</summary>
sealed class TenantHttpClient(HttpClient client, string tenantId)
{
    public Task<HttpResponseMessage> GetAsync(string path, CancellationToken cancellationToken = default) =>
        SendAsync(HttpMethod.Get, path, null, cancellationToken);

    public Task<HttpResponseMessage> DeleteAsync(string path, CancellationToken cancellationToken = default) =>
        SendAsync(HttpMethod.Delete, path, null, cancellationToken);

    public Task<HttpResponseMessage> PutAsync(string path, HttpContent? content, CancellationToken cancellationToken = default) =>
        SendAsync(HttpMethod.Put, path, content, cancellationToken);

    public Task<HttpResponseMessage> PostAsync(string path, HttpContent? content, CancellationToken cancellationToken = default) =>
        SendAsync(HttpMethod.Post, path, content, cancellationToken);

    public Task<HttpResponseMessage> PutAsJsonAsync<T>(string path, T body, CancellationToken cancellationToken = default) =>
        SendAsync(HttpMethod.Put, path, JsonContent.Create(body), cancellationToken);

    public Task<HttpResponseMessage> PostAsJsonAsync<T>(string path, T body, CancellationToken cancellationToken = default) =>
        SendAsync(HttpMethod.Post, path, JsonContent.Create(body), cancellationToken);

    public async Task<string> GetStringAsync(string path, CancellationToken cancellationToken = default)
    {
        using var response = await GetAsync(path, cancellationToken);
        return await response.EnsureSuccessStatusCode().Content.ReadAsStringAsync(cancellationToken);
    }

    public async Task<T?> GetFromJsonAsync<T>(string path, CancellationToken cancellationToken = default)
    {
        using var response = await GetAsync(path, cancellationToken);
        return await response.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<T>(cancellationToken);
    }

    public async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken = default)
    {
        request.Headers.Add("Tenant-Id", tenantId);
        return await client.SendAsync(request, cancellationToken);
    }

    async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, HttpContent? content, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, path) { Content = content };
        return await SendAsync(request, ct);
    }
}
