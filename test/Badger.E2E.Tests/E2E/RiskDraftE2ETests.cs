using Badger.Tests.Testing;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Badger;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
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
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Providers.Aggregates;
using Badger.Features.SourceUse.Handlers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class RiskDraftE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    [Fact]
    public async Task ShouldExposeFlatMcpWritesAndPreserveHistoryGivenStandaloneHost()
    {
        // Arrange
        await using var factory = E2EAppFactory.Create(broker);
        using var owner = factory.CreateClient();
        using var outsider = factory.CreateClient();
        await TenantInvitationTestSupport.LoginAsync(owner,
            $"risk-owner-{Guid.NewGuid():N}@example.com");
        await TenantInvitationTestSupport.LoginAsync(outsider,
            $"risk-outsider-{Guid.NewGuid():N}@example.com");
        var (tenantId, programId) = await CreateProgramAsync(owner);
        using var emptyResponse = await owner.ForTenant(tenantId).GetAsync($"/v1/risks?program_id={programId}", Xunit.TestContext.Current.CancellationToken);

        // Act
        using var createdResponse = await RiskDraftHttpRequests.CreateAsync(owner, $"{tenantId}", $"{programId}", Draft("r-01"));
        var registration = await ReadAsync(createdResponse);
        var riskId = registration.GetProperty("risk_id").GetString();
        using var duplicate = await RiskDraftHttpRequests.CreateAsync(owner, $"{tenantId}", $"{programId}", Draft("R-01"));
        var original = await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/risks/{riskId}/draft?program_id={programId}", 1);
        using var revisedResponse = await RiskDraftHttpRequests.ReviseAsync(owner, $"{tenantId}", $"{programId}", $"{riskId}", new
        {
            expected_revision = 1,
            title = "Provider outage",
            scenario = "Provider becomes unavailable",
            potential_effect = "Service requests cannot be processed",
            source_note = "Management observation",
        });
        using var staleResponse = await RiskDraftHttpRequests.ReviseAsync(owner, $"{tenantId}", $"{programId}", $"{riskId}", new
        {
            expected_revision = 1,
            title = "Stale",
            scenario = "Stale edit",
            potential_effect = "Unknown",
        });
        var revised = await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/risks/{riskId}/draft?program_id={programId}", 2);
        using var exact = await owner.ForTenant(tenantId).GetAsync($"/v1/risk-draft-revision?program_id={programId}&risk_id={riskId}&revision=1", Xunit.TestContext.Current.CancellationToken);
        var firstHistory = await WaitForHistoryPageAsync(owner.ForTenant(tenantId),
            $"/v1/risks/{riskId}/draft/revisions?program_id={programId}&limit=1&minimum_risk_revision=2");
        var historyCursor = firstHistory.NextCursor();
        Assert.NotNull(historyCursor);
        var secondHistory = await WaitForHistoryPageAsync(owner.ForTenant(tenantId),
            $"/v1/risks/{riskId}/draft/revisions?program_id={programId}&limit=1&cursor={Uri.EscapeDataString(historyCursor!)}");
        using var futureHistory = await owner.ForTenant(tenantId).GetAsync(
            $"/v1/risks/{riskId}/draft/revisions?program_id={programId}&minimum_risk_revision=3", Xunit.TestContext.Current.CancellationToken);
        using var invalidMinimumHistory = await owner.ForTenant(tenantId).GetAsync(
            $"/v1/risks/{riskId}/draft/revisions?program_id={programId}&minimum_risk_revision=0", Xunit.TestContext.Current.CancellationToken);
        using var malformedHistoryCursor = await owner.ForTenant(tenantId).GetAsync($"/v1/risks/{riskId}/draft/revisions?program_id={programId}&cursor=not-a-cursor", Xunit.TestContext.Current.CancellationToken);
        using var outsiderRead = await outsider.ForTenant(tenantId).GetAsync($"/v1/risks/{riskId}/draft?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
        using var outsiderList = await outsider.ForTenant(tenantId).GetAsync($"/v1/risks?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
        using var outsiderHistory = await outsider.ForTenant(tenantId).GetAsync($"/v1/risks/{riskId}/draft/revisions?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
        using var outsiderWrite = await RiskDraftHttpRequests.CreateAsync(outsider, $"{tenantId}", $"{programId}", Draft("R-02"));
        using var otherProgram = await owner.ForTenant(tenantId).GetAsync($"/v1/risks/{riskId}/draft?program_id={Guid.NewGuid()}", Xunit.TestContext.Current.CancellationToken);
        var otherTenant = await CreateProgramAsync(owner);
        using var otherTenantRead = await owner.ForTenant(otherTenant.TenantId).GetAsync($"/v1/risks/{riskId}/draft?program_id={otherTenant.ProgramId}", Xunit.TestContext.Current.CancellationToken);
        using var otherTenantHistory = await owner.ForTenant(otherTenant.TenantId).GetAsync($"/v1/risks/{riskId}/draft/revisions?program_id={otherTenant.ProgramId}", Xunit.TestContext.Current.CancellationToken);
        using var invalidLimit = await owner.ForTenant(tenantId).GetAsync($"/v1/risks?program_id={programId}&limit=201", Xunit.TestContext.Current.CancellationToken);
        using var invalidCursor = await owner.ForTenant(tenantId).GetAsync($"/v1/risks?program_id={programId}&cursor=invalid", Xunit.TestContext.Current.CancellationToken);
        using var listed = await owner.ForTenant(tenantId).GetAsync($"/v1/risks?program_id={programId}", Xunit.TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, emptyResponse.StatusCode);
        Assert.Empty((await ReadAsync(emptyResponse)).GetProperty("items").EnumerateArray());
        Assert.Equal(HttpStatusCode.OK, createdResponse.StatusCode);
        Assert.Equal("R-01", registration.GetProperty("identifier").GetString());
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("draft_unassessed", original.GetProperty("status").GetString());
        Assert.Equal("unresolved", original.GetProperty("owner_resolution").GetString());
        Assert.Equal(HttpStatusCode.OK, revisedResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, staleResponse.StatusCode);
        Assert.Equal("Provider becomes unavailable", revised.GetProperty("content")
            .GetProperty("scenario").GetString());
        Assert.Equal(HttpStatusCode.OK, exact.StatusCode);
        Assert.Equal("Provider stops responding", (await ReadAsync(exact))
            .GetProperty("content").GetProperty("scenario").GetString());
        Assert.Equal([1L], firstHistory.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("revision").GetInt64()));
        Assert.Equal("Provider stops responding", firstHistory.GetProperty("items")[0]
            .GetProperty("content").GetProperty("scenario").GetString());
        Assert.Equal([2L], secondHistory.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("revision").GetInt64()));
        Assert.Equal("Provider becomes unavailable", secondHistory.GetProperty("items")[0]
            .GetProperty("content").GetProperty("scenario").GetString());
        Assert.Equal(HttpStatusCode.Conflict, futureHistory.StatusCode);
        Assert.Equal("true", futureHistory.Headers.GetValues("Portia-Transient").Single());
        Assert.Equal(HttpStatusCode.BadRequest, invalidMinimumHistory.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, malformedHistoryCursor.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, outsiderRead.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, outsiderList.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, outsiderHistory.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, outsiderWrite.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherProgram.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherTenantRead.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherTenantHistory.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidLimit.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidCursor.StatusCode);
        Assert.Single((await ReadAsync(listed)).GetProperty("items").EnumerateArray());
        await using (var mcp = await McpScenario.ConnectAsync(owner,
                         new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
        {
            _ = await mcp.When("bdgrz.risk.draft.create", new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId,
                ["program_id"] = programId,
                ["risk_id"] = RiskDraftHttpRequests.RiskIdFor($"{tenantId}", $"{programId}", "R-02").ToString(),
                ["identifier"] = "R-02",
                ["title"] = "Change failure",
                ["scenario"] = "A release fails",
                ["potential_effect"] = "Users cannot access the service",
                ["source_note"] = "Management observation",
            }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            _ = await mcp.When("bdgrz.risk.draft.get", new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId,
                ["program_id"] = programId,
                ["risk_id"] = riskId,
            }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            _ = await mcp.When("bdgrz.risk.draft.list", new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId,
                ["program_id"] = programId,
            }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            _ = await mcp.When("bdgrz.risk.draft.revision.get", new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId,
                ["program_id"] = programId,
                ["risk_id"] = riskId,
                ["revision"] = 1,
            }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            _ = await mcp.When("bdgrz.risk.draft.revisions.list",
                new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantId,
                    ["program_id"] = programId,
                    ["risk_id"] = riskId,
                    ["limit"] = 1,
                    ["minimum_risk_revision"] = 2,
                }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            var futureHistoryMcp = await mcp.When("bdgrz.risk.draft.revisions.list",
                new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantId,
                    ["program_id"] = programId,
                    ["risk_id"] = riskId,
                    ["minimum_risk_revision"] = 3,
                }, Xunit.TestContext.Current.CancellationToken).ExpectFailure("Conflict");
            Assert.True(Assert.IsType<JsonElement>(futureHistoryMcp.Error)
                .GetProperty("isTransient").GetBoolean());
            var invalidMinimumHistoryMcp = await mcp.When("bdgrz.risk.draft.revisions.list",
                new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantId,
                    ["program_id"] = programId,
                    ["risk_id"] = riskId,
                    ["minimum_risk_revision"] = 0,
                }, Xunit.TestContext.Current.CancellationToken).ExpectFailure("Validation");
            Assert.False(Assert.IsType<JsonElement>(invalidMinimumHistoryMcp.Error)
                .GetProperty("isTransient").GetBoolean());
            _ = await mcp.When("bdgrz.risk.draft.revise", new Dictionary<string, object?>
            {
                ["command_id"] = Uuid.CreateVersion4().ToString(),
                ["tenant_id"] = tenantId,
                ["program_id"] = programId,
                ["risk_id"] = riskId,
                ["expected_revision"] = 2,
                ["title"] = "Provider outage",
                ["scenario"] = "Provider remains unavailable",
                ["potential_effect"] = "Service requests cannot be processed",
                ["source_note"] = "Management observation",
            }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
        }
        var third = await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/risks/{riskId}/draft?program_id={programId}", 3);
        Assert.Equal("Provider remains unavailable", third.GetProperty("content")
            .GetProperty("scenario").GetString());
        await using (var mcp = await McpScenario.ConnectAsync(outsider,
                         new Uri(outsider.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
        {
            _ = await mcp.When("bdgrz.risk.draft.get", new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId,
                ["program_id"] = programId,
                ["risk_id"] = riskId,
            }, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
            _ = await mcp.When("bdgrz.risk.draft.revisions.list",
                new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantId,
                    ["program_id"] = programId,
                    ["risk_id"] = riskId,
                }, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
        }
        using var secondRisk = await RiskDraftHttpRequests.CreateAsync(owner, $"{tenantId}", $"{programId}", Draft("R-03"));
        Assert.Equal(HttpStatusCode.OK, secondRisk.StatusCode);
        var secondRiskId = (await ReadAsync(secondRisk)).GetProperty("risk_id").GetString();
        _ = await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/risks/{secondRiskId}/draft?program_id={programId}", 1);
        _ = await WaitForHistoryPageAsync(owner.ForTenant(tenantId),
            $"/v1/risks/{secondRiskId}/draft/revisions?program_id={programId}&minimum_risk_revision=1");
        using var crossRiskHistoryCursor = await owner.ForTenant(tenantId).GetAsync(
            $"/v1/risks/{secondRiskId}/draft/revisions?program_id={programId}&cursor={Uri.EscapeDataString(historyCursor!)}", Xunit.TestContext.Current.CancellationToken);
        var secondProgramId = await CreateProgramForTenantAsync(owner, tenantId);
        using var crossProgramHistory = await owner.ForTenant(tenantId).GetAsync($"/v1/risks/{riskId}/draft/revisions?program_id={secondProgramId}", Xunit.TestContext.Current.CancellationToken);
        using var openApiResponse = await owner.GetAsync("/openapi/v1.json", TestContext.Current.CancellationToken);
        var openApi = await ReadAsync(openApiResponse);
        Assert.Equal(HttpStatusCode.OK, openApiResponse.StatusCode);
        var collection = openApi.GetProperty("paths").GetProperty(
            "/v1/risks/{risk_id}");
        var body = collection.GetProperty("put").GetProperty("requestBody")
            .GetProperty("content").GetProperty("application/json")
            .GetProperty("schema").GetProperty("properties");
        Assert.True(body.TryGetProperty("potential_effect", out _));
        Assert.False(body.TryGetProperty("tenant_id", out _));
        var historyOperation = openApi.GetProperty("paths").GetProperty(
                "/v1/risks/{risk_id}/draft/revisions")
            .GetProperty("get");
        Assert.True(historyOperation.GetProperty("responses").TryGetProperty("200", out _));
        Assert.True(historyOperation.GetProperty("responses").TryGetProperty("400", out _));
        foreach (var name in new[] { "limit", "cursor", "minimum_risk_revision" })
            Assert.Contains(historyOperation.GetProperty("parameters").EnumerateArray(), parameter =>
                parameter.GetProperty("name").GetString() == name &&
                parameter.GetProperty("in").GetString() == "query");
        Assert.Equal(HttpStatusCode.BadRequest, crossRiskHistoryCursor.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, crossProgramHistory.StatusCode);
    }

    [Fact]
    public async Task ShouldReturnTransientLagAndRecoverGivenSplitWorkerRestart()
    {
        // Arrange
        var applicationName = $"compliance-risk-split-{Guid.NewGuid():N}";
        using var worker = BuildWorker(applicationName);
        await worker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        await using var factory = E2EAppFactory.Create(broker, applicationName);
        var priorMode = TestHostMode.Current;
        HttpClient client;
        try
        {
            TestHostMode.Set("api");
            client = factory.CreateClient();
        }
        finally
        {
            TestHostMode.Set(priorMode);
        }
        using var owner = client;
        await TenantInvitationTestSupport.LoginAsync(owner,
            $"risk-split-owner-{Guid.NewGuid():N}@example.com");
        var (tenantId, programId) = await CreateProgramAsync(owner);
        await worker.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);

        // Act
        using var created = await RiskDraftHttpRequests.CreateAsync(owner, $"{tenantId}", $"{programId}", Draft("R-01"));
        var riskId = (await ReadAsync(created)).GetProperty("risk_id").GetString();
        using var laggedGet = await owner.ForTenant(tenantId).GetAsync($"/v1/risks/{riskId}/draft?program_id={programId}&minimum_revision=1", Xunit.TestContext.Current.CancellationToken);
        using var laggedList = await owner.ForTenant(tenantId).GetAsync($"/v1/risks?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
        using var laggedHistory = await owner.ForTenant(tenantId).GetAsync(
            $"/v1/risks/{riskId}/draft/revisions?program_id={programId}&minimum_risk_revision=1", Xunit.TestContext.Current.CancellationToken);
        using var restarted = BuildWorker(applicationName);
        await restarted.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        try
        {
            var projected = await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/risks/{riskId}/draft?program_id={programId}", 1);
            using var listed = await owner.ForTenant(tenantId).GetAsync($"/v1/risks?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
            var history = await WaitForHistoryPageAsync(owner.ForTenant(tenantId),
                $"/v1/risks/{riskId}/draft/revisions?program_id={programId}&minimum_risk_revision=1");

            // Assert
            Assert.Equal(HttpStatusCode.OK, created.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, laggedGet.StatusCode);
            Assert.Equal("true", laggedGet.Headers.GetValues("Portia-Transient").Single());
            Assert.Equal(HttpStatusCode.Conflict, laggedList.StatusCode);
            Assert.Equal("true", laggedList.Headers.GetValues("Portia-Transient").Single());
            Assert.Equal(HttpStatusCode.Conflict, laggedHistory.StatusCode);
            Assert.Equal("true", laggedHistory.Headers.GetValues("Portia-Transient").Single());
            Assert.Equal("draft_unassessed", projected.GetProperty("status").GetString());
            Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
            Assert.Equal([1L], history.GetProperty("items").EnumerateArray()
                .Select(item => item.GetProperty("revision").GetInt64()));
            await restarted.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            using var revised = await RiskDraftHttpRequests.ReviseAsync(owner, $"{tenantId}", $"{programId}", $"{riskId}", new
            {
                expected_revision = 1,
                title = "Provider outage",
                scenario = "Provider remains unavailable",
                potential_effect = "Service requests cannot be processed",
                source_note = "Management observation",
            });
            using var staleHistory = await owner.ForTenant(tenantId).GetAsync(
                $"/v1/risks/{riskId}/draft/revisions?program_id={programId}&minimum_risk_revision=2", Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, revised.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, staleHistory.StatusCode);
            Assert.Equal("true", staleHistory.Headers.GetValues("Portia-Transient").Single());
            using var resumed = BuildWorker(applicationName);
            await resumed.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            try
            {
                var recoveredHistory = await WaitForHistoryPageAsync(owner.ForTenant(tenantId),
                    $"/v1/risks/{riskId}/draft/revisions?program_id={programId}&minimum_risk_revision=2");
                Assert.Equal([1L, 2L], recoveredHistory.GetProperty("items").EnumerateArray()
                    .Select(item => item.GetProperty("revision").GetInt64()));
                Assert.Equal("Provider stops responding", recoveredHistory.GetProperty("items")[0]
                    .GetProperty("content").GetProperty("scenario").GetString());
                Assert.Equal("Provider remains unavailable", recoveredHistory.GetProperty("items")[1]
                    .GetProperty("content").GetProperty("scenario").GetString());
            }
            finally
            {
                await resumed.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            }
        }
        finally
        {
            await restarted.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        }
    }

    static object Draft(string identifier) => new
    {
        identifier,
        title = "Provider outage",
        scenario = "Provider stops responding",
        potential_effect = "Service requests cannot be processed",
        source_note = "Management observation",
    };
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

    static async Task<(Guid TenantId, Guid ProgramId)> CreateProgramAsync(HttpClient owner)
    {
        using var tenant = await owner.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
        {
            name = "Risk draft tenant",
            slug = $"risk-{Guid.NewGuid():N}"[..24],
        });
        Assert.Equal(HttpStatusCode.Created, tenant.StatusCode);
        var tenantId = Guid.Parse((await ReadAsync(tenant)).GetProperty("tenant_id").GetString()!);
        return (tenantId, await CreateProgramForTenantAsync(owner, tenantId));
    }

    static async Task<Guid> CreateProgramForTenantAsync(HttpClient owner, Guid tenantId)
    {
        await TeamAuthorityE2ESupport.WaitForFounderAdministrationAsync(owner, tenantId);
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var program = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/programs/{Uuid.CreateVersion4()}", new
            {
                name = "SOC 2",
                plan = new
                {
                    target_readiness_date = (string?)null,
                    target_type_i_as_of_date = (string?)null,
                    target_type_ii_start_date = (string?)null,
                    target_type_ii_end_date = (string?)null,
                    readiness_advisor = (string?)null,
                    audit_firm = (string?)null,
                },
            });
            if (program.StatusCode == HttpStatusCode.OK)
            {
                var programId = Guid.Parse((await ReadAsync(program))
                    .GetProperty("program_id").GetString()!);
                return programId;
            }
            Assert.True(program.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                await program.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }
        throw new TimeoutException("Program creation never became authorized after tenant bootstrap.");
    }

    static async Task<JsonElement> WaitForRevisionAsync(TenantHttpClient client, string path,
        int revision)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync($"{path}{(path.Contains('?') ? '&' : '?')}minimum_revision={revision}");
            if (response.StatusCode == HttpStatusCode.OK)
                return await ReadAsync(response);
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            await Task.Delay(250);
        }
        throw new TimeoutException("The risk draft projection did not catch up.");
    }

    static async Task<JsonElement> WaitForHistoryPageAsync(TenantHttpClient client, string path)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync(path);
            if (response.StatusCode == HttpStatusCode.OK)
                return await ReadAsync(response);
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("true", response.Headers.GetValues("Portia-Transient").Single());
            await Task.Delay(250);
        }
        throw new TimeoutException("The risk draft history projection did not catch up.");
    }

    static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        (await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync()))
        .RootElement.Clone();
}
