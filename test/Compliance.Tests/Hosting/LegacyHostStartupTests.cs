using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Bdgrz.Compliance.Tests.Hosting;

[Trait("Category", "WebIntegration")]
public sealed class LegacyHostStartupTests
{
    [Fact]
    public async Task ShouldStartAndProtectApiAndMcpGivenLegacyCombinedHost()
    {
        // Arrange
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("BDGRZ_DEVELOPER_AUTH", "true");
            builder.UseSetting("Fitz:Endpoint", "ws://127.0.0.1:4090/ws");
            builder.UseSetting("Fitz:ApplicationName", "legacy-startup-tests");
            builder.UseSetting("Cassie:ConnectionString", "Host=127.0.0.1;Port=55432;Database=postgres;Username=root;Password=unused");
            builder.ConfigureServices(services =>
            {
                foreach (var descriptor in services.Where(descriptor =>
                             descriptor.ServiceType == typeof(IHostedService) &&
                             descriptor.ImplementationType?.Name != "ComplianceReadinessLifecycle").ToArray())
                    services.Remove(descriptor);
            });
        });
        using var client = factory.CreateClient();

        // Act
        using var health = await client.GetAsync("/health/live", cancellationToken: TestContext.Current.CancellationToken);
        using var api = await client.GetAsync("/v1/application-relationships?application_id=123", cancellationToken: TestContext.Current.CancellationToken);
        using var mcp = await client.GetAsync("/mcp", cancellationToken: TestContext.Current.CancellationToken);
        var routes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>().Select(endpoint => endpoint.RoutePattern.RawText).ToArray();

        // Assert
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, api.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, mcp.StatusCode);
        Assert.Contains("/mcp", routes);
        Assert.DoesNotContain(routes, route => route?.Contains('?') == true);
    }
}
