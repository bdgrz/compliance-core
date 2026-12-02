using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Bdgrz.Compliance.Host.Api.Tests.Hosting;

[Trait("Category", "WebIntegration")]
public sealed class TenantHeaderOpenApiTests
{
    [Fact]
    public async Task ShouldDocumentTenantHeaderGivenCustomBoundTenantRoutes()
    {
        // Arrange
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("Compliance:Authentication:Mode", "Development");
            builder.UseSetting("Compliance:Authentication:Authority", "https://issuer.example/");
            builder.UseSetting("Compliance:Authentication:Audience", "compliance-api");
            builder.UseSetting("Compliance:Authentication:ClientId", "compliance-spa");
            builder.UseSetting("Compliance:Authentication:Scopes", "openid profile");
            builder.UseSetting("BDGRZ_SESSION_SIGNING_KEY", "bdgrz-test-session-signing-key-000001");
            builder.UseSetting("Cassie:ConnectionString", "Host=127.0.0.1;Port=55432;Database=postgres;Username=root;Password=test");
            builder.UseSetting("Fitz:Endpoint", "ws://127.0.0.1:4090/ws");
            builder.UseSetting("Fitz:ApplicationName", "tenant-header-contract-tests");
            builder.ConfigureServices(services =>
            {
                foreach (var service in services.Where(descriptor => descriptor.ServiceType == typeof(IHostedService) &&
                             descriptor.ImplementationType?.Name != "ComplianceReadinessLifecycle").ToArray())
                    services.Remove(service);
            });
        });
        using var client = factory.CreateClient();
        (string Path, string Method)[] routes =
        [
            ("/v1/system/members/{member_id}/work-digest-dispatches", "get"),
            ("/v1/system/members/{member_id}/work-digest-dispatches/retry-authorizations/{command_id}", "put"),
            ("/v1/auditor-requests/{auditor_request_id}", "get"),
            ("/v1/auditor-requests", "get"),
            ("/v1/audit-responses", "get"),
            ("/v1/sample-selections/{sample_selection_id}", "get"),
            ("/v1/work/{work_item_id}/claims/{command_id}", "put"),
            ("/v1/work/{work_item_id}/assignments/{command_id}", "put"),
            ("/v1/work/{work_item_id}/delegations/{command_id}", "put"),
            ("/v1/work/{work_item_id}/escalations/{command_id}", "put"),
            ("/v1/people/{person_id}", "put"),
            ("/v1/people/{person_id}/detail-changes/{command_id}", "post"),
            ("/v1/people/{person_id}/membership-correlations/{command_id}", "put"),
            ("/v1/applications/{application_id}/details", "put"),
            ("/v1/applications/{application_id}/change-previews", "post"),
            ("/v1/audit-packages/{package_id}", "get"),
            ("/v1/examinations/{examination_id}", "get"),
            ("/v1/type-i-baselines/{type_i_baseline_id}", "get"),
            ("/v1/examinations/{examination_id}/type-i-baseline-preview", "get"),
            ("/v1/observation-periods/{period_id}", "get"),
            ("/v1/observation-periods/{period_id}/close-preview", "get"),
            ("/v1/observation-period-closes/{close_id}", "get"),
            ("/v1/system-descriptions/{description_id}", "get"),
            ("/v1/system-descriptions/{description_id}/versions", "get"),
            ("/v1/system-descriptions/{description_id}/impact-preview", "get"),
        ];

        // Act
        using var document = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken));

        // Assert
        var paths = document.RootElement.GetProperty("paths");
        foreach (var (path, method) in routes)
        {
            var parameters = paths.GetProperty(path).GetProperty(method).GetProperty("parameters")
                .EnumerateArray().ToArray();
            var header = Assert.Single(parameters, parameter =>
                parameter.GetProperty("in").GetString() == "header" &&
                string.Equals(parameter.GetProperty("name").GetString(), "Tenant-Id", StringComparison.OrdinalIgnoreCase));
            Assert.True(header.GetProperty("required").GetBoolean());
            Assert.DoesNotContain(parameters, parameter =>
                parameter.GetProperty("in").GetString() == "header" &&
                parameter.GetProperty("name").GetString() == "tenant_id");
        }
    }
}
