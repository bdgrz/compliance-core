using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Bdgrz.Compliance.Features.UserIdentities.Services;

namespace Bdgrz.Compliance.Tests.E2E;

[Trait("Category", "FullStackE2E")]
public sealed class FullStackE2ETests
{
    [Fact]
    public async Task ShouldProvisionTenantAndReadItThroughMcpGivenIndependentHosts()
    {
        // Arrange
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        var ct = timeout.Token;
        await using var stack = new FullStack();
        await stack.StartAsync(ct);
        using var handler = new HttpClientHandler { CookieContainer = new CookieContainer() };
        using var client = new HttpClient(handler) { BaseAddress = stack.ApiAddress };
        var email = $"e2e-{Guid.NewGuid():N}@example.com";

        // Act
        using var login = await client.PostAsJsonAsync("/v1/developer-user-sessions",
            new { email_address = email }, ct);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var session = await client.GetFromJsonAsync<JsonDocument>("/auth/session", ct);
        Assert.NotNull(session);
        var userId = session.RootElement.GetProperty("id").GetString();
        Assert.False(string.IsNullOrEmpty(userId));
        var query = $"user_id={userId}&email_address={Uri.EscapeDataString(email)}";

        // Developer login reserves the address asynchronously. Prove it before issuing a challenge.
        await WaitForAsync(async () =>
        {
            using var response = await client.GetAsync($"/v1/user-email-addresses?{query}", ct);
            return response.IsSuccessStatusCode;
        }, ct);
        var challengeId = Guid.NewGuid();
        using var issued = await client.PutAsJsonAsync($"/v1/email-challenges/{challengeId}",
            new { user_id = userId, email_address = email }, ct);
        Assert.Equal(HttpStatusCode.OK, issued.StatusCode);

        DateTimeOffset? expiresAt = null;
        await WaitForAsync(async () =>
        {
            using var response = await client.GetAsync($"/v1/email-challenges?{query}", ct);
            if (!response.IsSuccessStatusCode)
                return false;
            using var body = await response.Content.ReadFromJsonAsync<JsonDocument>(ct);
            if (body is null || !body.RootElement.TryGetProperty("expires_at", out var expiry) ||
                expiry.ValueKind != JsonValueKind.String)
                return false;
            expiresAt = expiry.GetDateTimeOffset();
            return true;
        }, ct);

        // Derive the same per-run challenge token as the mock delivery service; no fixed key is used.
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Compliance:EmailDelivery:ActiveTokenKeyId"] = "e2e",
            ["Compliance:EmailDelivery:TokenKeys:e2e"] = stack.EmailTokenKey,
        }).Build();
        var token = EmailChallengeTokenKeys.FromConfiguration(configuration, allowDevelopmentKey: false)
            .Derive("e2e", Uuid.Parse(challengeId.ToString(), CultureInfo.InvariantCulture),
                Uuid.Parse(userId, CultureInfo.InvariantCulture), email, expiresAt!.Value);
        using var verified = await client.PutAsJsonAsync($"/v1/email-challenges/{challengeId}/verification",
            new { user_id = userId, email_address = email, token }, ct);
        Assert.Equal(HttpStatusCode.OK, verified.StatusCode);
        await WaitForAsync(async () =>
        {
            using var response = await client.GetAsync($"/v1/user-email-addresses?{query}", ct);
            if (!response.IsSuccessStatusCode)
                return false;
            using var body = await response.Content.ReadFromJsonAsync<JsonDocument>(ct);
            return body?.RootElement.GetProperty("verified").GetBoolean() == true;
        }, ct);

        var requestedTenantId = Guid.NewGuid();
        using var registered = await client.PostAsJsonAsync("/v1/tenants", new
        {
            tenant_id = requestedTenantId,
            name = "Full stack tenant",
            legal_name = "Full stack tenant LLC",
            slug = $"e2e-{Guid.NewGuid():N}"[..24],
        }, ct);
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        using var registration = await registered.Content.ReadFromJsonAsync<JsonDocument>(ct);
        Assert.NotNull(registration);
        var tenantId = registration.RootElement.GetProperty("tenant_id").GetString();
        Assert.Equal(requestedTenantId.ToString(), tenantId);

        // Assert: only the independent worker can complete provisioning in this topology.
        await WaitForAsync(async () =>
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/v1/tenant/provisioning-status");
            request.Headers.Add("Tenant-Id", tenantId);
            using var response = await client.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
                return false;
            using var body = await response.Content.ReadFromJsonAsync<JsonDocument>(ct);
            var status = body?.RootElement.GetProperty("status").GetString();
            Assert.NotEqual("rejected", status);
            return status == "completed";
        }, ct);

        await using var mcp = await McpScenario.ConnectAsync(client,
            new Uri(stack.McpAddress, "/mcp"), ct);
        var result = await mcp.When("bdgrz.tenant.provisioning_status.get",
            new Dictionary<string, object?> { ["tenant_id"] = tenantId }, ct).ExpectSuccess();
        Assert.NotNull(result.StructuredJson);
        var value = result.StructuredJson.Value.GetProperty("result");
        Assert.Equal(tenantId, value.GetProperty("tenant_id").GetString());
        Assert.Equal("completed", value.GetProperty("status").GetString());
    }

    static async Task WaitForAsync(Func<Task<bool>> predicate, CancellationToken ct)
    {
        while (!await predicate())
            await Task.Delay(250, ct);
    }
}
