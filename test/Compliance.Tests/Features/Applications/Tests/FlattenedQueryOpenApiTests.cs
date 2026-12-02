using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Bdgrz.Compliance.Tests.Features.Applications.Tests;

[Trait("Category", "WebIntegration")]
public sealed class FlattenedQueryOpenApiTests
{
    [Theory]
    [InlineData("/v1/application-relationships", "direction", "ApplicationRelationshipPage|PageOfApplicationRelationshipView")]
    [InlineData("/v1/application-boundary-references", "system_instance_id", "PageOfApplicationBoundaryReferenceView|PageOfApplicationBoundaryReferenceView")]
    [InlineData("/v1/application-import-rows", "state", "PageOfApplicationImportRowView|PageOfApplicationImportPreviewRow|PageOfApplicationImportMissingRow")]
    [InlineData("/v1/application-imports/{batch_id}/omission-proposal", "view", "ApplicationImportOmissionProposalView|ApplicationImportOmissionPreview")]
    public async Task ShouldDescribeEachRepresentationGivenSharedQueryRoute(string path, string selector,
        string representations)
    {
        // Arrange
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("BDGRZ_DEVELOPER_AUTH", "true");
            builder.UseSetting("Fitz:Endpoint", "ws://127.0.0.1:4090/ws");
            builder.UseSetting("Fitz:ApplicationName", "flattened-openapi-tests");
            builder.UseSetting("Cassie:ConnectionString", "Host=127.0.0.1;Port=55432;Database=postgres;Username=root;Password=test");
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Cassie:ConnectionString"] = "Host=127.0.0.1;Port=55432;Database=postgres;Username=root;Password=test",
                    ["Fitz:Endpoint"] = "ws://127.0.0.1:4090/ws",
                    ["Fitz:ApplicationName"] = "flattened-openapi-tests",
                }));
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
        using var response = await client.GetAsync("/openapi/v1.json", cancellationToken: TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStreamAsync(cancellationToken: TestContext.Current.CancellationToken));

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var paths = document.RootElement.GetProperty("paths");
        Assert.DoesNotContain(paths.EnumerateObject(), item => item.Name.Contains("__openapi_variant", StringComparison.Ordinal));
        var operation = paths.GetProperty(path).GetProperty("get");
        Assert.Contains(operation.GetProperty("parameters").EnumerateArray(), parameter =>
            parameter.GetProperty("name").GetString() == selector &&
            parameter.GetProperty("in").GetString() == "query" &&
            (!parameter.TryGetProperty("required", out var required) || !required.GetBoolean()));
        var schemas = operation.GetProperty("responses").GetProperty("200").GetProperty("content")
            .GetProperty("application/json").GetProperty("schema").GetProperty("anyOf");
        var expected = representations.Split('|');
        Assert.Equal(expected.Length, schemas.GetArrayLength());
        var references = schemas.EnumerateArray().Select(schema => schema.GetProperty("$ref").GetString()).ToArray();
        Assert.All(expected, name => Assert.Contains(references, reference => reference!.Contains(name, StringComparison.Ordinal)));
        Assert.True(operation.TryGetProperty("security", out _));
    }
}
