using System.Net;
using System.Text;
using System.Text.Json;
using Bdgrz.Compliance.Features.Authentication;
using Bdgrz.Compliance.Features.UserIdentities.Aggregates;
using Bdgrz.Compliance.Features.UserIdentities.Events;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Bdgrz.Compliance.Host.Api.Tests;

[Trait("Category", "WebIntegration")]
public sealed class ApiHostTests
{
    [Fact]
    public async Task ShouldExposeApiAndHealthButNotMcpGivenApiHost()
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();

        // Act
        using var health = await client.GetAsync("/health/live");
        using var mcp = await client.GetAsync("/mcp");
        var routes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>().Select(endpoint => endpoint.RoutePattern.RawText).ToArray();

        // Assert
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, mcp.StatusCode);
        Assert.Contains("/v1/applications", routes);
        Assert.DoesNotContain(routes, route => route?.Contains('?') == true);
        Assert.DoesNotContain("/mcp", routes);
    }

    [Fact]
    public async Task ShouldDescribeScopedQueryAndRouteIdentitiesGivenOpenApi()
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync("/openapi/v1.json");
        var content = await response.Content.ReadAsStringAsync();

        // Assert
        Assert.True(response.StatusCode == HttpStatusCode.OK, content);
        using var document = JsonDocument.Parse(content);
        var paths = document.RootElement.GetProperty("paths");
        var audit = paths.GetProperty("/v1/audit-responses").GetProperty("get");
        var revision = paths.GetProperty("/v1/applications/{application_id}/details").GetProperty("put");
        AssertParameter(audit, "auditor_request_id", "query");
        AssertParameter(revision, "application_id", "path");
        AssertParameter(revision, "command_id", "query");
        Assert.True(revision.TryGetProperty("security", out var security));
        Assert.NotEmpty(security.EnumerateArray());
    }

    [Fact]
    public async Task ShouldRequireAuthenticationBeforeRejectingUnknownSelectorGivenSharedRoute()
    {
        // Arrange
        await using var factory = Factory();
        using var anonymous = factory.CreateClient();
        using var authenticated = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        await AuthenticateAsync(factory, authenticated);
        var path = $"/v1/application-import-rows?batch_id={Uuid.CreateVersion4()}&state=unknown";

        // Act
        using var denied = await anonymous.GetAsync(path);
        using var invalid = await authenticated.GetAsync(path);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task ShouldRejectConflictingBodyIdentityGivenAuthenticatedRevision()
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        await AuthenticateAsync(factory, client);
        client.DefaultRequestHeaders.Add("Tenant-Id", Uuid.CreateVersion4().ToString());
        var application = Uuid.CreateVersion4();
        var command = Uuid.CreateVersion4();
        var body = $$"""{"application_id":"{{Uuid.CreateVersion4()}}","expected_revision":1,"name":"Payroll","purpose":"Pay staff","owner_reference":null}""";
        using var payload = new StringContent(body, Encoding.UTF8, "application/json");

        // Act
        using var response = await client.PutAsync($"/v1/applications/{application}/details?command_id={command}", payload);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    static void AssertParameter(JsonElement operation, string name, string location) =>
        Assert.Contains(operation.GetProperty("parameters").EnumerateArray(), parameter =>
            parameter.GetProperty("name").GetString() == name &&
            parameter.GetProperty("in").GetString() == location &&
            parameter.TryGetProperty("required", out var required) && required.GetBoolean());

    static async Task AuthenticateAsync(WebApplicationFactory<Program> factory, HttpClient client)
    {
        var user = Uuid.CreateVersion4();
        var identity = new UserIdentity(Uuid.CreateVersion4());
        await factory.Services.GetRequiredService<IEventStore>().AppendAsync(identity.Stream, 0,
            [DomainEventSeed.Attach(new UserIdentityRegistered(user, "test", "api-host-test", null), identity.Id, 1)]);
        var token = factory.Services.GetRequiredService<BdgrzSessionTokens>()
            .Issue(identity.Id, user, null, DateTimeOffset.UtcNow);
        client.DefaultRequestHeaders.Add("Cookie", $"bdgrz_session={token}");
    }

    static WebApplicationFactory<Program> Factory() => new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("BDGRZ_DEVELOPER_AUTH", "true");
        builder.UseSetting("Cassie:ConnectionString", "Host=127.0.0.1;Port=55432;Database=postgres;Username=root;Password=test");
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Cassie:ConnectionString"] = "Host=127.0.0.1;Port=55432;Database=postgres;Username=root;Password=test",
                ["Fitz:Endpoint"] = "ws://127.0.0.1:4090/ws",
                ["Fitz:ApplicationName"] = "compliance-api-tests",
                ["BDGRZ_DEVELOPER_AUTH"] = "true",
            }));
        builder.ConfigureServices(services =>
        {
            foreach (var descriptor in services.Where(descriptor => descriptor.ServiceType == typeof(IHostedService) &&
                         descriptor.ImplementationType?.Name != "ComplianceReadinessLifecycle").ToArray())
                services.Remove(descriptor);
            var store = new InMemoryEventStore();
            services.RemoveAll<IEventStore>();
            services.RemoveAll<IDomainEventReader>();
            services.AddSingleton<IEventStore>(store);
            services.AddSingleton<IDomainEventReader>(store);
            services.RemoveAll<IKvClient>();
            services.AddSingleton<IKvClient>(new InMemoryKvClient());
        });
    });
}
