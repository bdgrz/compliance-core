using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Badger;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Exports.Commands;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class ApplicationReplayE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    [Fact]
    public async Task ShouldReplayApplicationAndSystemInstanceReadsAfterWorkerRestartGivenTwoTenants()
    {
        // Arrange: create separate application streams and let their initial projections catch up.
        var applicationName = $"application-replay-{Guid.NewGuid():N}";
        var worker = BuildWorker(applicationName);
        await worker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        try
        {
            await using var factory = E2EAppFactory.Create(broker, applicationName);
            var previousMode = TestHostMode.Current;
            HttpClient owner;
            try
            {
                TestHostMode.Set("api");
                owner = factory.CreateClient();
            }
            finally
            {
                TestHostMode.Set(previousMode);
            }

            using (owner)
            {
                await TenantInvitationTestSupport.LoginAsync(owner,
                    $"application-replay-{Guid.NewGuid():N}@example.com");
                var first = await SeedAsync(owner, "Application Replay A");
                var second = await SeedAsync(owner, "Application Replay B");
                foreach (var scope in new[] { first, second })
                    _ = await WaitForHttpAsync(owner.ForTenant(scope.TenantId), scope.Path + "?minimum_revision=1",
                        document => document.GetProperty("revision").GetInt64() == 1);

                await worker.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);

                // Act: revise each application and register a system instance while its projector is stopped.
                foreach (var scope in new[] { first, second })
                {
                    using var revised = await owner.ForTenant(scope.TenantId).PutAsJsonAsync($"/v1/applications/{scope.ApplicationId}/details?command_id={Guid.NewGuid()}", new
                    {
                        expected_revision = 1,
                        name = scope.Label + " after worker restart",
                        purpose = "Updated while the Application projection worker is stopped",
                    }, cancellationToken: TestContext.Current.CancellationToken);
                    Assert.Equal(HttpStatusCode.OK, revised.StatusCode);

                    using var stale = await owner.ForTenant(scope.TenantId).GetAsync(scope.Path + "?minimum_revision=2", Xunit.TestContext.Current.CancellationToken);
                    Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);

                    using var registered = await owner.ForTenant(scope.TenantId).PutAsJsonAsync($"/v1/system-instances/{Guid.NewGuid()}", new
                    {
                        application_id = scope.ApplicationId,
                        expected_application_revision = 2,
                        name = scope.Label + " replay instance",
                        kind = "production",
                        source_identifier = scope.Label + "-replay-instance",
                    }, cancellationToken: TestContext.Current.CancellationToken);
                    Assert.Equal(HttpStatusCode.OK, registered.StatusCode);
                    scope.ReplayInstanceId = Guid.Parse((await ReadAsync(registered))
                        .GetProperty("system_instance_id").GetString()!);
                }

                // Act: a fresh worker with the same identity resumes both tenant checkpoints.
                var stoppedWorker = worker;
                worker = BuildWorker(applicationName);
                stoppedWorker.Dispose();
                await worker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);

                // Assert: HTTP and MCP expose revision history, actor snapshots, and both instances.
                await using var mcp = await McpScenario.ConnectAsync(owner,
                    new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);
                foreach (var scope in new[] { first, second })
                {
                    var current = await WaitForHttpAsync(owner.ForTenant(scope.TenantId),
                        scope.Path + "?minimum_revision=2", document =>
                            document.GetProperty("revision").GetInt64() == 2);
                    Assert.Equal(scope.TenantId.ToString(),
                        current.GetProperty("tenant_id").GetString());
                    Assert.Equal(scope.ApplicationId.ToString(),
                        current.GetProperty("application_id").GetString());
                    Assert.Equal(scope.Label + " after worker restart",
                        current.GetProperty("name").GetString());
                    AssertActorSnapshot(current, "last_changed_by",
                        "last_changed_by_member_id", "last_changed_by_display");

                    var historyPath = $"/v1/application-revisions?application_id={scope.ApplicationId}" +
                        "&minimum_application_revision=2";
                    var history = await WaitForHttpAsync(owner.ForTenant(scope.TenantId), historyPath, document =>
                        document.GetProperty("items").GetArrayLength() == 2);
                    AssertHistory(history.GetProperty("items"), scope);

                    var instanceListPath = $"/v1/system-instances?application_id={scope.ApplicationId}" +
                        "&minimum_application_revision=2";
                    var instances = await WaitForHttpAsync(owner.ForTenant(scope.TenantId), instanceListPath, document =>
                        document.GetProperty("items").GetArrayLength() == 2);
                    AssertInstanceIds(instances.GetProperty("items"), scope);
                    AssertActorSnapshot(Assert.Single(instances.GetProperty("items")
                        .EnumerateArray(), item => item.GetProperty("system_instance_id")
                        .GetString() == scope.ReplayInstanceId.ToString()), "declared_by",
                        "declared_by_member_id", "declared_by_display");

                    var mcpCurrent = await ReadToolAsync(mcp, "bdgrz.application.get",
                        new Dictionary<string, object?>
                        {
                            ["tenant_id"] = scope.TenantId,
                            ["application_id"] = scope.ApplicationId,
                            ["minimum_revision"] = 2,
                        });
                    Assert.Equal(scope.TenantId.ToString(),
                        mcpCurrent.GetProperty("tenant_id").GetString());
                    Assert.Equal(scope.Label + " after worker restart",
                        mcpCurrent.GetProperty("name").GetString());
                    AssertActorSnapshot(mcpCurrent, "last_changed_by",
                        "last_changed_by_member_id", "last_changed_by_display");

                    var mcpHistory = await ReadToolAsync(mcp,
                        "bdgrz.application.revision.list", new Dictionary<string, object?>
                        {
                            ["tenant_id"] = scope.TenantId,
                            ["application_id"] = scope.ApplicationId,
                            ["minimum_application_revision"] = 2,
                        });
                    AssertHistory(mcpHistory.GetProperty("items"), scope);

                    var mcpInstances = await ReadToolAsync(mcp,
                        "bdgrz.system_instance.list", new Dictionary<string, object?>
                        {
                            ["tenant_id"] = scope.TenantId,
                            ["application_id"] = scope.ApplicationId,
                            ["minimum_application_revision"] = 2,
                        });
                    AssertInstanceIds(mcpInstances.GetProperty("items"), scope);
                }
            }
        }
        finally
        {
            await worker.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            worker.Dispose();
        }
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

    static async Task<ReplayScope> SeedAsync(HttpClient owner, string label)
    {
        var tenant = await TenantRegistrationRequests.RegisterAsync(owner,
            new { name = label, slug = $"application-replay-{Guid.NewGuid():N}"[..24] });
        var tenantId = Guid.Parse(tenant.GetProperty("tenant_id").GetString()!);
        using var applicationResponse = await PutUntilAuthorizedAsync(owner.ForTenant(tenantId),
            $"/v1/applications/{Guid.NewGuid()}",
            new { name = label, purpose = "Prove replay after worker restart" });
        var applicationId = Guid.Parse((await ReadAsync(applicationResponse))
            .GetProperty("application_id").GetString()!);
        _ = await WaitForHttpAsync(owner.ForTenant(tenantId), $"/v1/applications/{applicationId}?minimum_revision=1",
            document => document.GetProperty("revision").GetInt64() == 1);
        using var instanceResponse = await PutUntilAuthorizedAsync(owner.ForTenant(tenantId),
            $"/v1/system-instances/{Guid.NewGuid()}", new
            {
                application_id = applicationId,
                expected_application_revision = 1,
                name = label + " initial instance",
                kind = "production",
                source_identifier = label + "-initial-instance",
            });
        var instanceId = Guid.Parse((await ReadAsync(instanceResponse))
            .GetProperty("system_instance_id").GetString()!);
        return new ReplayScope(label, tenantId, applicationId, $"/v1/applications/{applicationId}", instanceId);
    }

    static async Task<HttpResponseMessage> PutUntilAuthorizedAsync(TenantHttpClient client,
        string path, object body)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            var response = await client.PutAsJsonAsync(path, body);
            if (response.StatusCode == HttpStatusCode.OK)
                return response;
            Assert.True(response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound,
                await response.Content.ReadAsStringAsync());
            response.Dispose();
            await Task.Delay(250);
        }
        throw new TimeoutException($"PUT {path} remained unauthorized after tenant bootstrap.");
    }

    static async Task<JsonElement> WaitForHttpAsync(TenantHttpClient owner, string path,
        Func<JsonElement, bool> predicate)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.GetAsync(path);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                var document = await ReadAsync(response);
                if (predicate(document))
                    return document;
            }
            else
                Assert.True(response.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.NotFound,
                    await response.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }
        throw new TimeoutException($"HTTP read {path} did not reach the expected projection state.");
    }

    static async Task<JsonElement> ReadToolAsync(McpScenario mcp, string tool,
        Dictionary<string, object?> arguments)
    {
        var call = await mcp.When(tool, arguments).ExpectSuccess();
        return Assert.IsType<JsonElement>(call.StructuredJson).GetProperty("result");
    }

    static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        Assert.IsType<JsonElement>(await response.Content.ReadFromJsonAsync<JsonElement>());

    static void AssertHistory(JsonElement items, ReplayScope scope)
    {
        Assert.Equal([1L, 2L], items.EnumerateArray().Select(item =>
            item.GetProperty("revision").GetInt64()).Order());
        var second = Assert.Single(items.EnumerateArray(), item =>
            item.GetProperty("revision").GetInt64() == 2);
        Assert.Equal(scope.TenantId.ToString(), second.GetProperty("tenant_id").GetString());
        Assert.Equal(scope.ApplicationId.ToString(),
            second.GetProperty("application_id").GetString());
        Assert.Equal(scope.Label + " after worker restart", second.GetProperty("name").GetString());
        AssertActorSnapshot(second, "actor", "last_changed_by_member_id",
            "last_changed_by_display");
    }

    static void AssertInstanceIds(JsonElement items, ReplayScope scope)
    {
        Assert.Equal(new[] { scope.InitialInstanceId.ToString(), scope.ReplayInstanceId.ToString() }
                .Order(StringComparer.Ordinal),
            items.EnumerateArray().Select(item =>
                item.GetProperty("system_instance_id").GetString())
                .Order(StringComparer.Ordinal));
        Assert.All(items.EnumerateArray(), item =>
        {
            Assert.Equal(scope.TenantId.ToString(), item.GetProperty("tenant_id").GetString());
            Assert.Equal(scope.ApplicationId.ToString(),
                item.GetProperty("application_id").GetString());
        });
    }

    static void AssertActorSnapshot(JsonElement document, string actorKey,
        string memberIdKey, string displayKey)
    {
        var actor = document.GetProperty(actorKey);
        Assert.Equal("member", actor.GetProperty("kind").GetString());
        Assert.Equal(document.GetProperty(memberIdKey).GetString(), actor.GetProperty("id").GetString());
        Assert.Equal(document.GetProperty(displayKey).GetString(), actor.GetProperty("display").GetString());
    }

    sealed class ReplayScope(string label, Guid tenantId, Guid applicationId,
        string path, Guid initialInstanceId)
    {
        public string Label { get; } = label;
        public Guid TenantId { get; } = tenantId;
        public Guid ApplicationId { get; } = applicationId;
        public string Path { get; } = path;
        public Guid InitialInstanceId { get; } = initialInstanceId;
        public Guid ReplayInstanceId { get; set; }
    }
}
