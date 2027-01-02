using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Badger;
using Cntryl.Portia.Testing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Workforce.Aggregates;
namespace Badger.Tests.E2E;

/// <summary>
///     Broker proof for chunked population snapshots (EN-03b): a roster beyond the inline bound is
///     frozen across storage-chunk streams in split API/worker hosting, read and regenerated from
///     its source while the directory projection lags, and replays identically in a fresh host.
/// </summary>
[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class PopulationSnapshotE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    const int People = 640;

    [Fact]
    public async Task ShouldFreezeReadAndRegenerateChunkedRosterGivenSplitHostLagAndReplay()
    {
        // Arrange
        var applicationName = $"compliance-population-split-{Guid.NewGuid():N}";
        using var worker = BuildWorker(applicationName);
        await worker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        await using var factory = E2EAppFactory.Create(broker, applicationName);
        using var owner = ApiClient(factory);
        using var outsider = ApiClient(factory);
        var ownerEmail = $"population-owner-{Guid.NewGuid():N}@example.com";
        await TenantInvitationTestSupport.LoginAsync(owner, ownerEmail);
        await TenantInvitationTestSupport.LoginAsync(outsider,
            $"population-outsider-{Guid.NewGuid():N}@example.com");
        var tenantId = await CreateTenantAsync(owner);
        _ = await RecordWhenAuthorizedAsync(owner.ForTenant(tenantId), $"/v1/people/{Guid.NewGuid()}",
            new { display_name = "Person 0000" });
        await Parallel.ForEachAsync(Enumerable.Range(1, People - 1),
            new ParallelOptions { MaxDegreeOfParallelism = 8 }, async (index, ct) =>
            {
                using var response = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/people/{Guid.NewGuid()}",
                    new { display_name = $"Person {index.ToString("D4", CultureInfo.InvariantCulture)}" }, ct);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            });

        // Act
        var registration = await FreezeWhenCaughtUpAsync(owner.ForTenant(tenantId), "/v1/workforce-roster-snapshots");
        var snapshotId = registration.GetProperty("snapshot_id").GetString();
        var frozen = await WaitForOkAsync(owner.ForTenant(tenantId), $"/v1/workforce-roster-snapshots/{snapshotId}");
        var first = await WaitForOkAsync(owner.ForTenant(tenantId), $"/v1/workforce-roster-snapshots/{snapshotId}/manifest-regeneration");
        await worker.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        var duringLag = await WaitForOkAsync(owner.ForTenant(tenantId), $"/v1/workforce-roster-snapshots/{snapshotId}");
        var regeneratedDuringLag = await WaitForOkAsync(owner.ForTenant(tenantId), $"/v1/workforce-roster-snapshots/{snapshotId}/manifest-regeneration");
        using var outsiderRead = await outsider.ForTenant(tenantId).GetAsync($"/v1/workforce-roster-snapshots/{snapshotId}", Xunit.TestContext.Current.CancellationToken);
        using var outsiderRegenerate = await outsider.ForTenant(tenantId).GetAsync($"/v1/workforce-roster-snapshots/{snapshotId}/manifest-regeneration", Xunit.TestContext.Current.CancellationToken);
        using var restarted = BuildWorker(applicationName);
        await restarted.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        // The roster snapshot directory is not asserted here: it never projects in split-host
        // mode (#498), which predates chunking.
        await restarted.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        await using var replayFactory = E2EAppFactory.Create(broker, applicationName);
        using var replayClient = ApiClient(replayFactory);
        await TenantInvitationTestSupport.LoginAsync(replayClient, ownerEmail);
        var replayed = await WaitForOkAsync(replayClient.ForTenant(tenantId),
            $"/v1/workforce-roster-snapshots/{snapshotId}/manifest-regeneration");
        await using var mcp = await McpScenario.ConnectAsync(owner, new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);
        _ = await mcp.When("bdgrz.snapshot.workforce_roster.manifest_regenerate",
            new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId,
                ["snapshot_id"] = snapshotId,
            }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();

        // Assert
        Assert.Equal(People, frozen.GetProperty("row_count").GetInt64());
        Assert.Equal(People, frozen.GetProperty("people").GetArrayLength());
        Assert.Equal(registration.GetProperty("content_sha256").GetString(),
            frozen.GetProperty("content_sha256").GetString());
        Assert.Equal(frozen.GetProperty("content_sha256").GetString(),
            duringLag.GetProperty("content_sha256").GetString());
        Assert.Equal(People, duringLag.GetProperty("people").GetArrayLength());
        Assert.Equal(first.GetProperty("manifest_sha256").GetString(),
            regeneratedDuringLag.GetProperty("manifest_sha256").GetString());
        Assert.Equal(first.GetProperty("canonical_manifest").GetString(),
            replayed.GetProperty("canonical_manifest").GetString());
        Assert.Equal(first.GetProperty("manifest_sha256").GetString(),
            replayed.GetProperty("manifest_sha256").GetString());
        Assert.Equal(People, first.GetProperty("row_count").GetInt64());
        Assert.Equal(HttpStatusCode.NotFound, outsiderRead.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, outsiderRegenerate.StatusCode);
        await using var scope = replayFactory.Services.CreateAsyncScope();
        var stored = await Badger.Features.Snapshots.Projections.PopulationSnapshotContent.ReadAsync(
            scope.ServiceProvider.GetRequiredService<Cntryl.Portia.IAggregateReader>(),
            Cntryl.Portia.Uuid.Parse(tenantId.ToString(), CultureInfo.InvariantCulture),
            Cntryl.Portia.Uuid.Parse(snapshotId!, CultureInfo.InvariantCulture), "workforce_roster",
            CancellationToken.None);
        Assert.True(stored.IsSuccess);
        Assert.True(stored.Value.Snapshot.StoredChunkCount > 1,
            "A roster beyond the inline bound must be stored in several chunks.");
    }

    static HttpClient ApiClient(WebApplicationFactory<Program> factory)
    {
        var priorMode = TestHostMode.Current;
        try
        {
            TestHostMode.Set("api");
            return factory.CreateClient();
        }
        finally
        {
            TestHostMode.Set(priorMode);
        }
    }

    static async Task<Guid> CreateTenantAsync(HttpClient owner)
    {
        using var tenant = await owner.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
        {
            name = "Population tenant",
            slug = $"population-{Guid.NewGuid():N}"[..24],
        });
        Assert.Equal(HttpStatusCode.Created, tenant.StatusCode);
        return Guid.Parse((await ReadAsync(tenant)).GetProperty("tenant_id").GetString()!);
    }

    static async Task<string> RecordWhenAuthorizedAsync(TenantHttpClient owner, string path, object body)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.PutAsJsonAsync(path, body);
            if (response.StatusCode == HttpStatusCode.OK)
                return (await ReadAsync(response)).GetProperty("person_id").GetString()!;
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                await response.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }
        throw new TimeoutException("Recording a person never became authorized after tenant bootstrap.");
    }

    /// <summary>Retries the freeze while the roster projections catch up to their sources.</summary>
    static async Task<JsonElement> FreezeWhenCaughtUpAsync(TenantHttpClient owner, string path)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.PostAsJsonAsync(path, new { });
            if (response.StatusCode == HttpStatusCode.OK)
                return await ReadAsync(response);
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            await Task.Delay(250);
        }
        throw new TimeoutException("The roster freeze never caught up with its projections.");
    }

    static Task<JsonElement> WaitForOkAsync(TenantHttpClient client, string path) =>
        WaitForAsync(client, path, static _ => true);

    static async Task<JsonElement> WaitForAsync(TenantHttpClient client, string path,
        Func<JsonElement, bool> condition)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync(path);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                var body = await ReadAsync(response);
                if (condition(body))
                    return body;
            }
            else
                Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            await Task.Delay(250);
        }
        throw new TimeoutException($"{path} did not reach the expected state.");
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
        builder.Services.AddCompliance(builder.Configuration, developerAuthentication: true)
            .AddWorkers();
        return builder.Build();
    }

    static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        (await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync()))
        .RootElement.Clone();
}
