using System.Net;
using System.Text;
using System.Text.Json;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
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
        using var health = await client.GetAsync("/health/live", TestContext.Current.CancellationToken);
        using var mcp = await client.GetAsync("/mcp", TestContext.Current.CancellationToken);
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
        using var response = await client.GetAsync("/openapi/v1.json", TestContext.Current.CancellationToken);
        var content = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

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
    public async Task ShouldDescribeEachVariantSeparatelyGivenSharedQueryRoutes()
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        var descriptions = factory.Services.GetRequiredService<IApiDescriptionGroupCollectionProvider>()
            .ApiDescriptionGroups.Items.SelectMany(group => group.Items).ToArray();

        // Act
        var variants = descriptions.Select(description => (
                Name: description.ActionDescriptor.EndpointMetadata?
                    .OfType<PortiaOpenApiOperation>().SingleOrDefault()?.RequestType?.Name,
                description.RelativePath,
                RoutePattern: description.RoutePattern?.RawText))
            .Where(item => item.Name is not null).ToArray();

        // Assert
        var expected = new[]
        {
            ("ListDirectedApplicationRelationships", "v1/application-relationships/__openapi_variant/directed"),
            ("ListSystemInstanceBoundaryReferences", "v1/application-boundary-references/__openapi_variant/instance"),
            ("PreviewApplicationImport", "v1/application-import-rows/__openapi_variant/preview"),
            ("PreviewMissingApplicationImportRows", "v1/application-import-rows/__openapi_variant/missing"),
            ("PreviewApplicationImportOmissionProposal", "v1/application-imports/{batch_id}/omission-proposal/__openapi_variant/preview"),
        };
        foreach (var (name, path) in expected)
            Assert.True(variants.Any(item => item.Name == name && item.RelativePath == path &&
                item.RoutePattern == "/" + path),
                $"Missing {name} at {path}. Descriptions: {string.Join(", ", variants.Where(item => item.Name == name))}");
    }

    [Fact]
    public async Task ShouldRequireAuthenticationBeforeRejectingUnknownSelectorGivenSharedRoute()
    {
        // Arrange
        await using var factory = Factory();
        using var anonymous = factory.CreateClient();
        using var authenticated = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        await AuthenticateAsync(authenticated);
        var path = $"/v1/application-import-rows?batch_id={Uuid.CreateVersion4()}&state=unknown";

        // Act
        using var denied = await anonymous.GetAsync(path, TestContext.Current.CancellationToken);
        using var invalid = await authenticated.GetAsync(path, TestContext.Current.CancellationToken);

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
        await AuthenticateAsync(client);
        client.DefaultRequestHeaders.Add("Tenant-Id", Uuid.CreateVersion4().ToString());
        var application = Uuid.CreateVersion4();
        var command = Uuid.CreateVersion4();
        var body = $$"""{"application_id":"{{Uuid.CreateVersion4()}}","expected_revision":1,"name":"Payroll","purpose":"Pay staff","owner_reference":null}""";
        using var payload = new StringContent(body, Encoding.UTF8, "application/json");

        // Act
        using var response = await client.PutAsync($"/v1/applications/{application}/details?command_id={command}",
            payload, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    static void AssertParameter(JsonElement operation, string name, string location) =>
        Assert.Contains(operation.GetProperty("parameters").EnumerateArray(), parameter =>
            parameter.GetProperty("name").GetString() == name &&
            parameter.GetProperty("in").GetString() == location &&
            parameter.TryGetProperty("required", out var required) && required.GetBoolean());

    static async Task AuthenticateAsync(HttpClient client)
    {
        using var body = new StringContent("{\"email_address\":\"api-host-test@example.com\"}",
            Encoding.UTF8, "application/json");
        using var login = await client.PostAsync("/v1/developer-user-sessions", body);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var cookie = string.Join("; ", login.Headers.GetValues("Set-Cookie")
            .Select(value => value.Split(';')[0]));
        client.DefaultRequestHeaders.Add("Cookie", cookie);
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
