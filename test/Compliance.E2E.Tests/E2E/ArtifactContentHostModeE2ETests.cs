using System.Net;
using Cntryl.Portia;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.Artifacts.Contracts;
using Bdgrz.Compliance.Features.Artifacts.Models;
using Bdgrz.Compliance.Features.Artifacts.Persistence;
using Bdgrz.Compliance.Features.NamedRecords.Contracts;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Tenants.Processes;
using Bdgrz.Compliance.Tests.Features.AccessControl.Tests;
using Bdgrz.Compliance;
using Bdgrz.Compliance.Features.Exports.Commands;
using Bdgrz.Compliance.Features.Incidents.Commands;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
using Bdgrz.Compliance.Features.TechnologyInventory.Aggregates;
using Bdgrz.Compliance.Tests;
namespace Bdgrz.Compliance.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class ArtifactContentHostModeE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>, IDisposable
{
    const string DeliveryKey = "AQIDBAUGBwgJCgsMDQ4PEBESExQVFhcYGRobHB0eHyA=";
    readonly string _root = Path.Combine(Path.GetTempPath(), $"bdgrz-artifacts-e2e-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task ShouldStoreVerifyAndDeliverContentGivenStandaloneHost()
    {
        // Arrange
        await using var factory = Configure(E2EAppFactory.Create(broker));
        using var http = factory.CreateClient();
        using var ready = await http.GetAsync("/health/ready", CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
        var store = factory.Services.GetRequiredService<IArtifactContentStore>();
        var inspector = factory.Services.GetRequiredService<IArtifactInspector>();
        var tenantId = Uuid.CreateVersion4();
        var bytes = "standalone evidence"u8.ToArray();

        // Act
        var written = await store.StoreIfAbsentAsync(tenantId, new MemoryStream(bytes), ct: Xunit.TestContext.Current.CancellationToken);
        var inspection = await inspector.InspectAsync(written.Content, ct: Xunit.TestContext.Current.CancellationToken);
        var delivery = await store.IssueDeliveryAsync(written.Content, TimeSpan.FromMinutes(1), ct: Xunit.TestContext.Current.CancellationToken);
        await using var delivered = await Assert.IsType<LocalArtifactContentStore>(store)
            .OpenDeliveryAsync(delivery!.Location);

        // Assert
        Assert.False(written.AlreadyPresent);
        Assert.Equal(ArtifactInspectionState.NotInspected, inspection.State);
        Assert.NotNull(delivered);
        Assert.Equal(bytes, await ReadAllAsync(delivered));
    }

    [Fact]
    public async Task ShouldShareTenantScopedContentGivenSplitApiAndWorkerHosts()
    {
        // Arrange
        var applicationName = $"compliance-split-artifacts-{Guid.NewGuid():N}";
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = "Development",
        });
        builder.Configuration["Fitz:Endpoint"] = broker.WebSocketEndpoint;
        builder.Configuration["Fitz:ApplicationName"] = applicationName;
        builder.Configuration["Fitz:StartupTimeoutSeconds"] = "30";
        builder.Configuration["Artifacts:LocalContentRoot"] = _root;
        builder.Configuration["Artifacts:LocalDeliveryKey"] = DeliveryKey;
        builder.Services.AddCompliance(builder.Configuration, developerAuthentication: true).AddWorkers();
        using var worker = builder.Build();
        await worker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        try
        {
            await using var factory = Configure(E2EAppFactory.Create(broker, applicationName));
            var previousMode = TestHostMode.Current;
            HttpClient http;
            try
            {
                TestHostMode.Set("api");
                http = factory.CreateClient();
            }
            finally
            {
                TestHostMode.Set(previousMode);
            }

            using var client = http;
            using var ready = await client.GetAsync("/health/ready", CancellationToken.None);
            Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
            var apiStore = factory.Services.GetRequiredService<IArtifactContentStore>();
            var workerStore = worker.Services.GetRequiredService<IArtifactContentStore>();
            var tenantA = Uuid.CreateVersion4();
            var tenantB = Uuid.CreateVersion4();
            var bytes = "split-host evidence"u8.ToArray();

            // Act
            var written = await apiStore.StoreIfAbsentAsync(tenantA, new MemoryStream(bytes), ct: Xunit.TestContext.Current.CancellationToken);
            await using var workerRead = await workerStore.OpenVerifiedAsync(written.Content, ct: Xunit.TestContext.Current.CancellationToken);
            await using var crossTenant = await workerStore.OpenVerifiedAsync(
                written.Content with { TenantId = tenantB }, ct: Xunit.TestContext.Current.CancellationToken);
            var repeated = await workerStore.StoreIfAbsentAsync(tenantA, new MemoryStream(bytes), ct: Xunit.TestContext.Current.CancellationToken);
            var tenantBWrite = await workerStore.StoreIfAbsentAsync(tenantB, new MemoryStream(bytes), ct: Xunit.TestContext.Current.CancellationToken);
            var delivery = await apiStore.IssueDeliveryAsync(written.Content, TimeSpan.FromMinutes(1), ct: Xunit.TestContext.Current.CancellationToken);
            await using var delivered = await Assert.IsType<LocalArtifactContentStore>(workerStore)
                .OpenDeliveryAsync(delivery!.Location);

            // Assert
            Assert.NotNull(workerRead);
            Assert.Equal(bytes, await ReadAllAsync(workerRead));
            Assert.Null(crossTenant);
            Assert.True(repeated.AlreadyPresent);
            Assert.False(tenantBWrite.AlreadyPresent);
            Assert.NotNull(delivered);
            Assert.Equal(bytes, await ReadAllAsync(delivered));
        }
        finally
        {
            await worker.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        }
    }

    WebApplicationFactory<Program> Configure(WebApplicationFactory<Program> factory) =>
        factory.WithWebHostBuilder(host =>
        {
            host.UseSetting("Artifacts:LocalContentRoot", _root);
            host.UseSetting("Artifacts:LocalDeliveryKey", DeliveryKey);
        });

    static async Task<byte[]> ReadAllAsync(Stream stream)
    {
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer);
        return buffer.ToArray();
    }
}
