using System.Net;
using Bdgrz.Compliance.Features.Applications.Queries;
using Cntryl.Portia;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Bdgrz.Compliance.Tests.Features.Applications.Tests;

/// <summary>Exercises endpoint selection for flattened routes that share a path.</summary>
[Trait("Category", "WebIntegration")]
public sealed class FlattenedQueryRouteTests
{
    [Theory]
    [InlineData("/v1/application-relationships?application_id=123", nameof(ListApplicationRelationships))]
    [InlineData("/v1/application-relationships?application_id=123&direction=outgoing", nameof(ListDirectedApplicationRelationships))]
    [InlineData("/v1/application-relationships?direction=incoming&application_id=123", nameof(ListDirectedApplicationRelationships))]
    [InlineData("/v1/application-boundary-references?application_id=123", nameof(ListApplicationBoundaryReferences))]
    [InlineData("/v1/application-boundary-references?application_id=123&system_instance_id=456", nameof(ListSystemInstanceBoundaryReferences))]
    [InlineData("/v1/application-import-rows?batch_id=123", nameof(ListApplicationImportRows))]
    [InlineData("/v1/application-import-rows?batch_id=123&state=preview", nameof(PreviewApplicationImport))]
    [InlineData("/v1/application-import-rows?state=missing&batch_id=123", nameof(PreviewMissingApplicationImportRows))]
    [InlineData("/v1/application-imports/123/omission-proposal", nameof(GetApplicationImportOmissionProposal))]
    [InlineData("/v1/application-imports/123/omission-proposal?view=preview", nameof(PreviewApplicationImportOmissionProposal))]
    public async Task ShouldSelectTheExpectedRequestGivenFlattenedRouteAndQuery(string uri, string expectedRequest)
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync(uri, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(expectedRequest, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("/v1/application-relationships?application_id=123&direction=incoming&direction=outgoing")]
    [InlineData("/v1/application-boundary-references?application_id=123&system_instance_id=1&system_instance_id=2")]
    [InlineData("/v1/application-import-rows?batch_id=123&state=unknown")]
    [InlineData("/v1/application-import-rows?batch_id=123&state=preview&state=missing")]
    [InlineData("/v1/application-imports/123/omission-proposal?view=unknown")]
    [InlineData("/v1/application-imports/123/omission-proposal?view=preview&view=preview")]
    public async Task ShouldRejectInvalidOrRepeatedSelectorGivenFlattenedRoute(string uri)
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync(uri, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    static WebApplicationFactory<Program> Factory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("BDGRZ_DEVELOPER_AUTH", "true");
            builder.UseSetting("Fitz:Endpoint", "ws://127.0.0.1:4090/ws");
            builder.UseSetting("Fitz:ApplicationName", "flattened-route-tests");
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Cassie:ConnectionString"] = "Host=127.0.0.1;Port=55432;Database=postgres;Username=root;Password=unused",
                    ["Fitz:Endpoint"] = "ws://127.0.0.1:4090/ws",
                    ["Fitz:ApplicationName"] = "flattened-route-tests",
                }));
            builder.ConfigureServices(services =>
            {
                foreach (var descriptor in services.Where(descriptor =>
                             descriptor.ServiceType == typeof(IHostedService) &&
                             descriptor.ImplementationType?.Name != "ComplianceReadinessLifecycle").ToArray())
                    services.Remove(descriptor);
                services.AddSingleton<IStartupFilter>(new ObserveMatchedRequest());
            });
        });

    // Stop after routing to test selection independently of authentication and handler storage.
    sealed class ObserveMatchedRequest : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.UseRouting();
            app.Use(async (context, nextMiddleware) =>
            {
                var endpoint = context.GetEndpoint();
                var requestType = endpoint?.Metadata.GetMetadata<PortiaOpenApiOperation>()?.RequestType;
                if (requestType is null)
                {
                    if (endpoint?.RequestDelegate is { } reject)
                        await reject(context);
                    else
                        await nextMiddleware(context);
                    return;
                }

                await context.Response.WriteAsync(requestType.Name);
            });
            next(app);
        };
    }
}
