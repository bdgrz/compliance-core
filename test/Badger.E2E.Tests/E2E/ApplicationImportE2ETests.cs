using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Badger;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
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
using Badger.Features.Providers.Rules;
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
using Badger.Features.Providers.Projections;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class ApplicationImportE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    [Fact]
    public async Task ShouldStageAndPreviewWithoutApplicationEventsGivenStandaloneHost()
    {
        // Arrange
        await using var factory = E2EAppFactory.Create(broker);
        using var owner = factory.CreateClient();
        using var outsider = factory.CreateClient();
        await TenantInvitationTestSupport.LoginAsync(owner,
            $"import-owner-{Guid.NewGuid():N}@example.com");
        await TenantInvitationTestSupport.LoginAsync(outsider,
            $"import-outsider-{Guid.NewGuid():N}@example.com");
        var tenantId = await CreateTenantAsync(owner);
        var submissionId = Guid.NewGuid();
        var rows = Enumerable.Range(1, 200).Select(number => new
        {
            source_record_id = number == 2 ? "record-1" : number == 3 ? " " : $"record-{number}",
            name = number == 2 ? " " : $"Application {number}",
            purpose = "Inventory observation",
            owner_reference = (string?)null,
        }).ToArray();
        var body = new
        {
            submission_id = submissionId,
            source_key = "tenant_list",
            source_namespace = "primary",
            coverage = "partial",
            rows,
        };

        // Act
        var first = await StageWhenAuthorizedAsync(owner.ForTenant(tenantId), body);
        using var replayResponse = await PutStageAsync(owner.ForTenant(tenantId), body);
        using var bodyTenantResponse = await PutStageAsync(owner.ForTenant(tenantId), new
        {
            tenant_id = Guid.NewGuid(),
            body.submission_id,
            body.source_key,
            body.source_namespace,
            body.coverage,
            body.rows,
        });
        using var changedResponse = await PutStageAsync(owner.ForTenant(tenantId), new
        {
            body.submission_id,
            body.source_key,
            body.source_namespace,
            body.coverage,
            rows = new[] { new { source_record_id = "record-1", name = "Changed",
                purpose = "Changed", owner_reference = (string?)null } },
        });
        var replay = await ReadAsync(replayResponse);
        var projected = await WaitForBatchAsync(owner.ForTenant(tenantId), $"/v1/application-imports/{first.GetProperty("batch_id").GetString()}");
        using var futureRevision = await owner.ForTenant(tenantId).GetAsync($"/v1/application-imports/{first.GetProperty("batch_id").GetString()}?minimum_revision=2", Xunit.TestContext.Current.CancellationToken);
        using var rowsResponse = await owner.ForTenant(tenantId).GetAsync($"/v1/application-import-rows?batch_id={first.GetProperty("batch_id").GetString()}&limit=137", Xunit.TestContext.Current.CancellationToken);
        var firstPage = await ReadAsync(rowsResponse);
        var cursor = firstPage.NextCursor();
        using var nextResponse = await owner.ForTenant(tenantId).GetAsync(
            $"/v1/application-import-rows?batch_id={first.GetProperty("batch_id").GetString()}&limit=137&cursor={Uri.EscapeDataString(cursor!)}", Xunit.TestContext.Current.CancellationToken);
        var nextPage = await ReadAsync(nextResponse);
        using var invalidCursor = await owner.ForTenant(tenantId).GetAsync($"/v1/application-import-rows?batch_id={first.GetProperty("batch_id").GetString()}&cursor=not-a-cursor", Xunit.TestContext.Current.CancellationToken);
        using var invalidLimit = await owner.ForTenant(tenantId).GetAsync($"/v1/application-import-rows?batch_id={first.GetProperty("batch_id").GetString()}&state=preview&limit=201", Xunit.TestContext.Current.CancellationToken);
        using var secondStageResponse = await PutStageAsync(owner.ForTenant(tenantId), Body(Guid.NewGuid()));
        Assert.Equal(HttpStatusCode.OK, secondStageResponse.StatusCode);
        var secondStage = await ReadAsync(secondStageResponse);
        _ = await WaitForBatchAsync(owner.ForTenant(tenantId), $"/v1/application-imports/{secondStage.GetProperty("batch_id").GetString()}");
        using var crossBatchCursor = await owner.ForTenant(tenantId).GetAsync(
            $"/v1/application-import-rows?batch_id={secondStage.GetProperty("batch_id").GetString()}&cursor={Uri.EscapeDataString(cursor!)}", Xunit.TestContext.Current.CancellationToken);
        using var oversized = await PutStageAsync(owner.ForTenant(tenantId), new
        {
            submission_id = Guid.NewGuid(),
            source_key = "tenant_list",
            source_namespace = "primary",
            coverage = "partial",
            rows = Enumerable.Range(1, 1000).Select(number => new
            {
                source_record_id = $"large-{number}",
                name = "Application",
                purpose = new string('p', 2000),
                owner_reference = (string?)null,
            }).ToArray(),
        });
        using var previewResponse = await owner.ForTenant(tenantId).GetAsync($"/v1/application-import-rows?batch_id={first.GetProperty("batch_id").GetString()}&state=preview&limit=3", Xunit.TestContext.Current.CancellationToken);
        var preview = await ReadAsync(previewResponse);
        using var deniedBatch = await outsider.ForTenant(tenantId).GetAsync($"/v1/application-imports/{first.GetProperty("batch_id").GetString()}", Xunit.TestContext.Current.CancellationToken);
        using var deniedRows = await outsider.ForTenant(tenantId).GetAsync($"/v1/application-import-rows?batch_id={first.GetProperty("batch_id").GetString()}", Xunit.TestContext.Current.CancellationToken);
        using var deniedPreview = await outsider.ForTenant(tenantId).GetAsync($"/v1/application-import-rows?batch_id={first.GetProperty("batch_id").GetString()}&state=preview", Xunit.TestContext.Current.CancellationToken);
        using var deniedStage = await PutStageAsync(outsider.ForTenant(tenantId), Body(Guid.NewGuid()));
        using var alienBatch = await owner.ForTenant(Guid.NewGuid()).GetAsync(
            $"/v1/application-imports/{first.GetProperty("batch_id").GetString()}", Xunit.TestContext.Current.CancellationToken);
        var secondTenantId = await CreateTenantAsync(owner);
        _ = await StageWhenAuthorizedAsync(owner.ForTenant(secondTenantId), Body(Guid.NewGuid()));
        using var crossTenantBatch = await owner.ForTenant(secondTenantId).GetAsync(
            $"/v1/application-imports/{first.GetProperty("batch_id").GetString()}", Xunit.TestContext.Current.CancellationToken);
        using var crossTenantRows = await owner.ForTenant(secondTenantId).GetAsync(
            $"/v1/application-import-rows?batch_id={first.GetProperty("batch_id").GetString()}", Xunit.TestContext.Current.CancellationToken);
        using var crossTenantPreview = await owner.ForTenant(secondTenantId).GetAsync(
            $"/v1/application-import-rows?batch_id={first.GetProperty("batch_id").GetString()}&state=preview", Xunit.TestContext.Current.CancellationToken);
        using var cancellation = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/application-imports/{first.GetProperty("batch_id").GetString()}/cancellations/{Guid.NewGuid()}", new
        {
            expected_revision = 1,
            reason = "The source was superseded before acceptance.",
        }, cancellationToken: TestContext.Current.CancellationToken);
        var canceled = await WaitForBatchRevisionAsync(owner.ForTenant(tenantId), $"/v1/application-imports/{first.GetProperty("batch_id").GetString()}", 3);
        using var futureCancellation = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/application-imports/{first.GetProperty("batch_id").GetString()}/cancellations/{Guid.NewGuid()}", new
        {
            expected_revision = 4,
            reason = "A stale cancellation must not win.",
        }, cancellationToken: TestContext.Current.CancellationToken);
        using var deniedCancellation = await outsider.ForTenant(tenantId).PutAsJsonAsync($"/v1/application-imports/{first.GetProperty("batch_id").GetString()}/cancellations/{Guid.NewGuid()}", new
        {
            expected_revision = 3,
            reason = "Unauthorized",
        }, cancellationToken: TestContext.Current.CancellationToken);
        using var applications = await owner.ForTenant(tenantId).GetAsync("/v1/applications", Xunit.TestContext.Current.CancellationToken);
        var applicationsBody = await ReadAsync(applications);
        var applicationEvents = new List<DomainEvent>();
        var store = factory.Services.GetRequiredService<IEventStore>();
        await foreach (var record in store.ReadAsync(
                           EventStreamPattern.ForPattern(tenantId.ToString(), "applications"),
                           EventCursor.Start, CancellationToken.None))
            applicationEvents.Add(record.Event);
        var importEvents = new List<DomainEvent>();
        await foreach (var record in store.ReadAsync(
                           EventStreamPattern.ForPattern(tenantId.ToString(), "application_imports"),
                           EventCursor.Start, CancellationToken.None))
            importEvents.Add(record.Event);

        // Assert
        Assert.Equal(HttpStatusCode.OK, replayResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, bodyTenantResponse.StatusCode);
        Assert.Equal(first.GetProperty("batch_id").GetString(),
            replay.GetProperty("batch_id").GetString());
        Assert.Equal(HttpStatusCode.Conflict, changedResponse.StatusCode);
        Assert.Equal(200, projected.GetProperty("row_count").GetInt32());
        Assert.Equal(HttpStatusCode.Conflict, futureRevision.StatusCode);
        Assert.Equal("true", futureRevision.Headers.GetValues("Portia-Transient").Single());
        Assert.Equal(3, projected.GetProperty("invalid_count").GetInt32());
        Assert.Equal(137, firstPage.GetProperty("items").GetArrayLength());
        Assert.Equal(63, nextPage.GetProperty("items").GetArrayLength());
        Assert.Equal(HttpStatusCode.BadRequest, invalidCursor.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidLimit.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, crossBatchCursor.StatusCode);
        Assert.Equal(HttpStatusCode.OK, oversized.StatusCode);
        Assert.Equal("duplicate", preview.GetProperty("items")[0]
            .GetProperty("match_state").GetString());
        Assert.Contains("duplicate_source_record_id", preview.GetProperty("items")[0]
            .GetProperty("acceptance_blockers").EnumerateArray()
            .Select(item => item.GetString()));
        Assert.Equal(HttpStatusCode.NotFound, deniedBatch.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deniedRows.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deniedPreview.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deniedStage.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, alienBatch.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, crossTenantBatch.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, crossTenantRows.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, crossTenantPreview.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, cancellation.StatusCode);
        Assert.Equal(3, canceled.GetProperty("revision").GetInt64());
        Assert.Equal("canceled", canceled.GetProperty("state").GetString());
        Assert.Equal(HttpStatusCode.Conflict, futureCancellation.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deniedCancellation.StatusCode);
        Assert.Empty(applicationsBody.GetProperty("items").EnumerateArray());
        Assert.Empty(applicationEvents);
        Assert.Equal(5, importEvents.Count);
        await using (var mcp = await McpScenario.ConnectAsync(owner,
                         new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
        {
            var stagedByMcp = new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId,
                ["submission_id"] = Guid.NewGuid(),
                ["source_key"] = "tenant_list",
                ["source_namespace"] = "mcp",
                ["coverage"] = "partial",
                ["rows"] = new[]
                {
                    new Dictionary<string, object?>
                    {
                        ["source_record_id"] = "mcp-record-1",
                        ["name"] = "MCP inventory row",
                        ["purpose"] = "MCP binder coverage",
                        ["owner_reference"] = null,
                    },
                },
            };
            _ = await mcp.When("bdgrz.application_import.stage", stagedByMcp, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            var arguments = new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId,
                ["batch_id"] = first.GetProperty("batch_id").GetString(),
            };
            _ = await mcp.When("bdgrz.application_import.get", arguments, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            _ = await mcp.When("bdgrz.application_import.rows.list", arguments, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            _ = await mcp.When("bdgrz.application_import.preview", arguments, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
        }
        await using (var mcp = await McpScenario.ConnectAsync(outsider,
                         new Uri(outsider.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
        {
            _ = await mcp.When("bdgrz.application_import.stage", new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId,
                ["submission_id"] = Guid.NewGuid(),
                ["source_key"] = "tenant_list",
                ["source_namespace"] = "mcp",
                ["coverage"] = "partial",
                ["rows"] = new[]
                {
                    new Dictionary<string, object?>
                    {
                        ["source_record_id"] = "outsider-record-1",
                        ["name"] = "Unauthorized row",
                        ["purpose"] = "Authorization coverage",
                        ["owner_reference"] = null,
                    },
                },
            }, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
            _ = await mcp.When("bdgrz.application_import.get", new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId,
                ["batch_id"] = first.GetProperty("batch_id").GetString(),
            }, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
            _ = await mcp.When("bdgrz.application_import.rows.list", new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId,
                ["batch_id"] = first.GetProperty("batch_id").GetString(),
            }, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
            _ = await mcp.When("bdgrz.application_import.preview", new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId,
                ["batch_id"] = first.GetProperty("batch_id").GetString(),
            }, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
        }
    }

    [Fact]
    public async Task ShouldReplayPreexistingImportGivenSplitWorkerRestart()
    {
        // Arrange
        var applicationName = $"compliance-split-import-{Guid.NewGuid():N}";
        using var worker = BuildWorker(applicationName);
        await worker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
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
        await TenantInvitationTestSupport.LoginAsync(owner,
            $"split-import-owner-{Guid.NewGuid():N}@example.com");
        var tenantId = await CreateTenantAsync(owner);
        var first = await StageWhenAuthorizedAsync(owner.ForTenant(tenantId), Body(Guid.NewGuid()));
        _ = await WaitForBatchAsync(owner.ForTenant(tenantId),
            $"/v1/application-imports/{first.GetProperty("batch_id").GetString()}");
        await worker.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);

        // Act
        using var stageResponse = await PutStageAsync(owner.ForTenant(tenantId), Body(Guid.NewGuid()));
        Assert.Equal(HttpStatusCode.OK, stageResponse.StatusCode);
        var staged = await ReadAsync(stageResponse);
        using var lagged = await owner.ForTenant(tenantId).GetAsync($"/v1/application-import-rows?batch_id={staged.GetProperty("batch_id").GetString()}&state=preview&minimum_revision=1", Xunit.TestContext.Current.CancellationToken);
        using var restarted = BuildWorker(applicationName);
        await restarted.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        try
        {
            var projected = await WaitForBatchAsync(owner.ForTenant(tenantId), $"/v1/application-imports/{staged.GetProperty("batch_id").GetString()}");
            using var previewResponse = await owner.ForTenant(tenantId).GetAsync($"/v1/application-import-rows?batch_id={staged.GetProperty("batch_id").GetString()}&state=preview", Xunit.TestContext.Current.CancellationToken);
            var preview = await ReadAsync(previewResponse);

            // Assert
            Assert.Equal(HttpStatusCode.Conflict, lagged.StatusCode);
            Assert.Equal("true", lagged.Headers.GetValues("Portia-Transient").Single());
            Assert.Equal(1, projected.GetProperty("row_count").GetInt32());
            Assert.Equal(HttpStatusCode.OK, previewResponse.StatusCode);
            Assert.Single(preview.GetProperty("items").EnumerateArray());
            var store = factory.Services.GetRequiredService<IEventStore>();
            var applicationEvents = new List<DomainEvent>();
            await foreach (var record in store.ReadAsync(
                               EventStreamPattern.ForPattern(tenantId.ToString(), "applications"),
                               EventCursor.Start, CancellationToken.None))
                applicationEvents.Add(record.Event);
            Assert.Empty(applicationEvents);
        }
        finally
        {
            await restarted.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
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

    static object Body(Guid submissionId) => new
    {
        submission_id = submissionId,
        source_key = "tenant_list",
        source_namespace = "primary",
        coverage = "partial",
        rows = new[] { new { source_record_id = "record-1", name = "Payroll",
            purpose = "Inventory observation", owner_reference = (string?)null } },
    };

    static async Task<Guid> CreateTenantAsync(HttpClient owner)
    {
        using var response = await owner.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
        {
            name = "Application import tenant",
            slug = $"import-{Guid.NewGuid():N}"[..24],
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return Guid.Parse((await ReadAsync(response)).GetProperty("tenant_id").GetString()!);
    }

    /// <summary>Stages through the idempotent PUT route; the submission id of the body is the route identity.</summary>
    static async Task<HttpResponseMessage> PutStageAsync(TenantHttpClient client, object body)
    {
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(body));
        var submission = document.RootElement.GetProperty("submission_id").GetGuid();
        return await client.PutAsJsonAsync($"/v1/application-imports/{submission}", body);
    }

    static async Task<JsonElement> StageWhenAuthorizedAsync(TenantHttpClient owner, object body)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await PutStageAsync(owner, body);
            if (response.StatusCode == HttpStatusCode.OK)
                return await ReadAsync(response);
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                await response.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }
        throw new TimeoutException("Import staging never became authorized after tenant bootstrap.");
    }

    static async Task<JsonElement> WaitForBatchAsync(TenantHttpClient owner, string batchPath)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.GetAsync(batchPath);
            if (response.StatusCode == HttpStatusCode.OK)
                return await ReadAsync(response);
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            await Task.Delay(250);
        }
        throw new TimeoutException("Import projection did not catch up with the staged source.");
    }

    static async Task<JsonElement> WaitForBatchRevisionAsync(TenantHttpClient owner, string batchPath,
        long revision)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.GetAsync(
                $"{batchPath}?minimum_revision={revision}");
            if (response.StatusCode == HttpStatusCode.OK)
                return await ReadAsync(response);
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            await Task.Delay(250);
        }
        throw new TimeoutException("Import projection did not catch up with the cancellation.");
    }

    static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        (await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync())).RootElement.Clone();
}
