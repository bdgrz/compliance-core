using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Badger;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Evidence.Models;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.Providers.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class ProviderRegisterE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRetainAuthoredHistoryGivenProviderRevisionInStandaloneOrSplitHost(bool split)
    {
        // Arrange
        var applicationName = $"compliance-provider-{Guid.NewGuid():N}";
        using var worker = split ? BuildWorker(applicationName) : null;
        if (worker is not null)
            await worker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        await using var factory = E2EAppFactory.Create(broker, applicationName);
        var previousMode = TestHostMode.Current;
        HttpClient client;
        try
        {
            TestHostMode.Set(split ? "api" : "in-process");
            client = factory.CreateClient();
        }
        finally
        {
            TestHostMode.Set(previousMode);
        }
        using var owner = client;
        await TenantInvitationTestSupport.LoginAsync(owner, $"provider-{Guid.NewGuid():N}@example.com");
        var tenantId = await CreateTenantAsync(owner);
        await TeamAuthorityE2ESupport.WaitForFounderAdministrationAsync(owner, tenantId);
        var registration = await RecordWhenAuthorizedAsync(owner.ForTenant(tenantId), "/v1/providers");
        await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/providers/{registration.ProviderId}", 1);
        if (worker is not null)
            await worker.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);

        // Act
        using var revised = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/provider-revisions/{Guid.NewGuid()}", new
        {
            provider_id = registration.ProviderId,
            expected_revision = 1,
            content = new { name = "Revised supplier", provider_kind = "vendor" },
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Accepted, revised.StatusCode);
        if (split)
        {
            using var lagging = await owner.ForTenant(tenantId).GetAsync($"/v1/providers/{registration.ProviderId}?minimum_revision=2", Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Conflict, lagging.StatusCode);
            Assert.Equal("true", lagging.Headers.GetValues("Portia-Transient").Single());
        }
        using var restartedWorker = split ? BuildWorker(applicationName) : null;
        if (restartedWorker is not null)
            await restartedWorker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/providers/{registration.ProviderId}", 2);

        // Assert
        using var historical = await owner.ForTenant(tenantId).GetAsync($"/v1/provider-revision?provider_id={registration.ProviderId}&revision=1", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, historical.StatusCode);
        var original = await historical.Content.ReadFromJsonAsync<ProviderDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(1, original!.Revision);
        Assert.Equal("Original supplier", original.Content.Name);
        using var currentResponse = await owner.ForTenant(tenantId).GetAsync($"/v1/providers/{registration.ProviderId}", Xunit.TestContext.Current.CancellationToken);
        var current = await currentResponse.Content.ReadFromJsonAsync<ProviderDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(2, current!.Revision);
        Assert.Equal("Revised supplier", current.Content.Name);
        await using var mcp = await McpScenario.ConnectAsync(owner, new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);
        var mcpHistory = await mcp.When("bdgrz.provider.revision.get", new Dictionary<string, object?>
        {
            ["tenant_id"] = tenantId,
            ["provider_id"] = registration.ProviderId,
            ["revision"] = 1,
        }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
        Assert.Equal(1, Assert.IsType<JsonElement>(mcpHistory.StructuredJson)
            .GetProperty("result").GetProperty("revision").GetInt64());
        var otherTenantId = await CreateTenantAsync(owner);
        await TeamAuthorityE2ESupport.WaitForFounderAdministrationAsync(owner, otherTenantId);
        await RecordWhenAuthorizedAsync(owner.ForTenant(otherTenantId), "/v1/providers");
        using var foreign = await owner.ForTenant(otherTenantId).GetAsync($"/v1/providers/{registration.ProviderId}", Xunit.TestContext.Current.CancellationToken);
        using var foreignHistory = await owner.ForTenant(otherTenantId).GetAsync($"/v1/provider-revision?provider_id={registration.ProviderId}&revision=1", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreignHistory.StatusCode);
        if (restartedWorker is not null)
            await restartedWorker.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
    }

    IHost BuildWorker(string applicationName)
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = "Development",
        });
        builder.Configuration["Fitz:Endpoint"] = broker.WebSocketEndpoint;
        builder.Configuration["Fitz:ApplicationName"] = applicationName;
        builder.Configuration["Fitz:StartupTimeoutSeconds"] = "30";
        builder.Services.AddCompliance(builder.Configuration, developerAuthentication: true).AddWorkers();
        return builder.Build();
    }

    static async Task<Guid> CreateTenantAsync(HttpClient client)
    {
        using var response = await client.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
        {
            name = "Provider tenant",
            slug = $"provider-{Guid.NewGuid():N}"[..24],
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TenantDocument>())!.TenantId;
    }

    static async Task<RegistrationDocument> RecordWhenAuthorizedAsync(TenantHttpClient client, string path)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            var providerId = Guid.NewGuid();
            using var response = await client.PutAsJsonAsync($"{path}/{providerId}", new
            {
                content = new { name = "Original supplier", provider_kind = "vendor" },
            });
            if (response.StatusCode == HttpStatusCode.Accepted)
                return new RegistrationDocument(providerId);
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                await response.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }
        throw new TimeoutException("The explicit organization provider management grant was not projected.");
    }

    static async Task WaitForRevisionAsync(TenantHttpClient client, string path, long revision)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync($"{path}{(path.Contains('?') ? '&' : '?')}minimum_revision={revision}");
            if (response.StatusCode == HttpStatusCode.OK)
            {
                var view = await response.Content.ReadFromJsonAsync<ProviderDocument>();
                Assert.Equal(revision, view!.Revision);
                return;
            }
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Conflict,
                await response.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }
        throw new TimeoutException($"Provider revision {revision} was not projected.");
    }

    sealed record TenantDocument([property: JsonPropertyName("tenant_id")] Guid TenantId);
    sealed record RegistrationDocument([property: JsonPropertyName("provider_id")] Guid ProviderId);
    sealed record ProviderDocument(long Revision, ContentDocument Content);
    sealed record ContentDocument(string Name);
}
