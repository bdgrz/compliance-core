using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Badger;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.Providers.Handlers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class WorkforceSourceE2ETests(BrokerStackFixture broker) : IClassFixture<BrokerStackFixture>
{
    [Fact]
    public async Task ShouldRecordAndReconcileAttributedSourceGivenStandaloneHost()
    {
        // Arrange
        await using var factory = E2EAppFactory.Create(broker);
        using var owner = factory.CreateClient();
        using var otherTenantOwner = factory.CreateClient();
        await TenantInvitationTestSupport.LoginAsync(owner, $"source-owner-{Guid.NewGuid():N}@example.com");
        await TenantInvitationTestSupport.LoginAsync(otherTenantOwner,
            $"source-other-tenant-{Guid.NewGuid():N}@example.com");
        var tenantId = await CreateTenantAsync(owner);
        var personId = await RecordPersonAsync(owner.ForTenant(tenantId));
        var otherTenantId = await CreateTenantAsync(otherTenantOwner);
        var otherTenantPersonId = await RecordPersonAsync(otherTenantOwner.ForTenant(otherTenantId));
        using var otherTenantRecorded = await otherTenantOwner.ForTenant(otherTenantId).PostAsJsonAsync(
            "/v1/workforce-source-observations", Source(otherTenantPersonId),
            Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, otherTenantRecorded.StatusCode);
        var otherTenantObservationId = (await ReadAsync(otherTenantRecorded))
            .GetProperty("observation_id").GetString();
        var otherTenantPath = $"/v1/workforce-source-observations/{otherTenantObservationId}";
        _ = await WaitAsync(otherTenantOwner.ForTenant(otherTenantId), $"{otherTenantPath}?minimum_revision=1");
        using var recorded = await owner.ForTenant(tenantId).PostAsJsonAsync("/v1/workforce-source-observations", Source(personId), Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, recorded.StatusCode);
        var observationId = (await ReadAsync(recorded)).GetProperty("observation_id").GetString();
        var path = $"/v1/workforce-source-observations/{observationId}";
        _ = await WaitAsync(owner.ForTenant(tenantId), $"{path}?minimum_revision=1");

        // Act
        await using var mcp = await McpScenario.ConnectAsync(owner, new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);
        using var previewResponse = await owner.ForTenant(tenantId).GetAsync($"{path}/preview", Xunit.TestContext.Current.CancellationToken);
        var preview = await ReadAsync(previewResponse);
        await Assert.ThrowsAsync<ModelContextProtocol.McpProtocolException>(async () =>
            await mcp.When("bdgrz.workforce.source.reconcile", new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId,
                ["observation_id"] = observationId,
                ["expected_revision"] = 1,
                ["expected_target_revision"] = 1,
                ["outcome"] = "accepted",
                ["note"] = "HRIS source checked",
            }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess());
        await AssertConcurrentDecisionReplayAsync(owner.ForTenant(tenantId), path);
        var reconciled = await WaitAsync(owner.ForTenant(tenantId), $"{path}?minimum_revision=2");
        using var crossTenantRead = await owner.ForTenant(otherTenantId).GetAsync(otherTenantPath, Xunit.TestContext.Current.CancellationToken);
        using var crossTenantPreview = await owner.ForTenant(otherTenantId).GetAsync($"{otherTenantPath}/preview", Xunit.TestContext.Current.CancellationToken);
        using var crossTenantDecision = await owner.ForTenant(otherTenantId).PutAsJsonAsync($"{otherTenantPath}/decision", Decision(), Xunit.TestContext.Current.CancellationToken);
        using var otherTenantRead = await otherTenantOwner.ForTenant(otherTenantId).GetAsync(otherTenantPath, Xunit.TestContext.Current.CancellationToken);
        _ = await mcp.When("bdgrz.workforce.source.preview", new Dictionary<string, object?>
        {
            ["tenant_id"] = tenantId,
            ["observation_id"] = observationId,
        }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();

        // Assert
        Assert.Equal(HttpStatusCode.OK, previewResponse.StatusCode);
        Assert.Equal("authoritative", preview.GetProperty("source_authority").GetString());
        Assert.True(preview.GetProperty("can_accept").GetBoolean());
        Assert.True(reconciled.GetProperty("accepted_for_current_revision").GetBoolean());
        Assert.Equal("member", reconciled.GetProperty("decision").GetProperty("actor").GetProperty("kind").GetString());
        Assert.Equal("hris", reconciled.GetProperty("source").GetProperty("source_kind").GetString());
        Assert.Equal(HttpStatusCode.NotFound, crossTenantRead.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, crossTenantPreview.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, crossTenantDecision.StatusCode);
        Assert.Equal(HttpStatusCode.OK, otherTenantRead.StatusCode);
    }

    [Fact]
    public async Task ShouldRecoverSourceProjectionAndAcceptanceGivenSplitWorkerRestart()
    {
        // Arrange
        var applicationName = $"compliance-source-split-{Guid.NewGuid():N}";
        using var worker = BuildWorker(applicationName);
        await worker.StartAsync(Xunit.TestContext.Current.CancellationToken);
        await using var factory = E2EAppFactory.Create(broker, applicationName);
        var previousMode = TestHostMode.Current;
        HttpClient client;
        try
        {
            TestHostMode.Set("api");
            client = factory.CreateClient();
        }
        finally
        {
            TestHostMode.Set(previousMode);
        }
        using var owner = client;
        await TenantInvitationTestSupport.LoginAsync(owner, $"source-split-{Guid.NewGuid():N}@example.com");
        var tenantId = await CreateTenantAsync(owner);
        var personId = await RecordPersonAsync(owner.ForTenant(tenantId));
        using var otherTenantOwner = factory.CreateClient();
        await TenantInvitationTestSupport.LoginAsync(otherTenantOwner,
            $"source-split-other-{Guid.NewGuid():N}@example.com");
        var otherTenantId = await CreateTenantAsync(otherTenantOwner);
        var otherTenantPersonId = await RecordPersonAsync(otherTenantOwner.ForTenant(otherTenantId));
        await worker.StopAsync(Xunit.TestContext.Current.CancellationToken);

        // Act
        using var recorded = await owner.ForTenant(tenantId).PostAsJsonAsync("/v1/workforce-source-observations", Source(personId), Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, recorded.StatusCode);
        var observationId = (await ReadAsync(recorded)).GetProperty("observation_id").GetString();
        var path = $"/v1/workforce-source-observations/{observationId}";
        using var lagged = await owner.ForTenant(tenantId).GetAsync($"{path}?minimum_revision=1", Xunit.TestContext.Current.CancellationToken);
        using var restarted = BuildWorker(applicationName);
        await restarted.StartAsync(Xunit.TestContext.Current.CancellationToken);
        try
        {
            _ = await WaitAsync(owner.ForTenant(tenantId), $"{path}?minimum_revision=1");
            await AssertConcurrentDecisionReplayAsync(owner.ForTenant(tenantId), path);
            using var otherTenantRecorded = await otherTenantOwner.ForTenant(otherTenantId).PostAsJsonAsync(
                "/v1/workforce-source-observations", Source(otherTenantPersonId), Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Created, otherTenantRecorded.StatusCode);
            var otherTenantObservationId = (await ReadAsync(otherTenantRecorded))
                .GetProperty("observation_id").GetString();
            var otherTenantPath = $"/v1/workforce-source-observations/{otherTenantObservationId}";
            _ = await WaitAsync(otherTenantOwner.ForTenant(otherTenantId), $"{otherTenantPath}?minimum_revision=1");
            using var crossTenantRead = await owner.ForTenant(otherTenantId).GetAsync(otherTenantPath, Xunit.TestContext.Current.CancellationToken);
            using var crossTenantPreview = await owner.ForTenant(otherTenantId).GetAsync($"{otherTenantPath}/preview", Xunit.TestContext.Current.CancellationToken);
            using var crossTenantDecision = await owner.ForTenant(otherTenantId).PutAsJsonAsync($"{otherTenantPath}/decision", Decision(), Xunit.TestContext.Current.CancellationToken);
            using var otherTenantRead = await otherTenantOwner.ForTenant(otherTenantId).GetAsync(otherTenantPath, Xunit.TestContext.Current.CancellationToken);
            var recovered = await WaitAsync(owner.ForTenant(tenantId), $"{path}?minimum_revision=2");

            // Assert
            Assert.Equal(HttpStatusCode.Conflict, lagged.StatusCode);
            Assert.Equal("true", lagged.Headers.GetValues("Portia-Transient").Single());
            Assert.True(recovered.GetProperty("accepted_for_current_revision").GetBoolean());
            Assert.Equal(1, recovered.GetProperty("decision").GetProperty("target_revision").GetInt64());
            Assert.Equal(HttpStatusCode.NotFound, crossTenantRead.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, crossTenantPreview.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, crossTenantDecision.StatusCode);
            Assert.Equal(HttpStatusCode.OK, otherTenantRead.StatusCode);
        }
        finally
        {
            await restarted.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        }
    }

    static object Source(string personId) => new
    {
        source = new { source_kind = "hris", source_system = "people-system", source_record_id = "worker-100", source_revision = "v1" },
        target_kind = "person",
        target_id = personId,
        expected_target_revision = 1,
        observed_at = DateTimeOffset.UtcNow.AddDays(-1),
        facts = new { person = new { display_name = "Ada", work_email = "ada@example.com" } },
    };

    static object Decision() => new { expected_revision = 1, expected_target_revision = 1, outcome = "accepted", note = "HRIS source checked" };

    static async Task AssertConcurrentDecisionReplayAsync(TenantHttpClient owner, string path)
    {
        var decisions = await Task.WhenAll(Enumerable.Range(0, 2)
            .Select(_ => owner.PutAsJsonAsync($"{path}/decision", Decision())));
        try
        {
            Assert.Contains(decisions, response => response.StatusCode == HttpStatusCode.OK);
            Assert.All(decisions, response => Assert.True(
                response.StatusCode is HttpStatusCode.OK or HttpStatusCode.Conflict,
                $"Unexpected concurrent decision status: {response.StatusCode}"));
        }
        finally
        {
            foreach (var decision in decisions)
                decision.Dispose();
        }

        using var replay = await owner.PutAsJsonAsync($"{path}/decision", Decision());
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
    }

    static async Task<string> CreateTenantAsync(HttpClient client)
    {
        using var created = await client.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
        {
            name = "Source tenant",
            slug = $"source-{Guid.NewGuid():N}"[..24],
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        return (await ReadAsync(created)).GetProperty("tenant_id").GetString()!;
    }

    static async Task<string> RecordPersonAsync(TenantHttpClient client)
    {
        var requestedPersonId = Guid.NewGuid();
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var created = await client.PutAsJsonAsync($"/v1/people/{requestedPersonId}",
                new { display_name = "Ada", work_email = "ada@example.com" });
            if (created.StatusCode == HttpStatusCode.OK)
            {
                var personId = (await ReadAsync(created)).GetProperty("person_id").GetString()!;
                _ = await WaitAsync(client, $"/v1/people/{personId}?minimum_revision=1");
                return personId;
            }
            Assert.True(created.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound,
                await created.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }
        throw new TimeoutException("Source person recording never became authorized.");
    }

    static async Task<JsonElement> WaitAsync(TenantHttpClient client, string path)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync(path);
            if (response.StatusCode == HttpStatusCode.OK)
                return await ReadAsync(response);
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            await Task.Delay(250);
        }
        throw new TimeoutException($"{path} did not catch up.");
    }

    IHost BuildWorker(string applicationName)
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = "Development" });
        builder.Configuration["Fitz:Endpoint"] = broker.WebSocketEndpoint;
        builder.Configuration["Fitz:ApplicationName"] = applicationName;
        builder.Configuration["Fitz:StartupTimeoutSeconds"] = "30";
        builder.Services.AddCompliance(builder.Configuration, developerAuthentication: true).AddWorkers();
        return builder.Build();
    }

    static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        (await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync())).RootElement.Clone();
}
