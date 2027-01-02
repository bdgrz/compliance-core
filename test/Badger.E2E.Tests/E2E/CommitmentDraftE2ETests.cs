using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Badger;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Aggregates;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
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
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Policies.Aggregates;
using Badger.Features.SourceUse.Handlers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class CommitmentDraftE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    static readonly string[] CustomerDataBasis = ["customer_data"];

    [Fact]
    public async Task ShouldPreserveFourDraftKindsAndDenyDisclosureGivenStandaloneHost()
    {
        // Arrange
        await using var factory = E2EAppFactory.Create(broker);
        using var owner = factory.CreateClient();
        using var outsider = factory.CreateClient();
        await TenantInvitationTestSupport.LoginAsync(owner,
            $"commitment-owner-{Guid.NewGuid():N}@example.com");
        await TenantInvitationTestSupport.LoginAsync(outsider,
            $"commitment-outsider-{Guid.NewGuid():N}@example.com");
        var (tenantId, programId, serviceId) = await CreateServiceAsync(owner);
        var providerId = await CreateSubserviceProviderAsync(owner, tenantId);
        using var empty = await owner.ForTenant(tenantId).GetAsync($"/v1/commitment-drafts?program_id={programId}", Xunit.TestContext.Current.CancellationToken);

        // Act
        using var created = await CommitmentHttpRequests.CreateAsync(owner, $"{tenantId}", $"{programId}", new
        {
            service_id = serviceId,
            kind = "service_commitment",
            identifier = " sc-01 ",
            statement = "Management's draft service promise",
            context = "Not reviewed",
            source_reference = "Contract section 4",
        });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var registration = await ReadAsync(created);
        var draftId = registration.GetProperty("draft_id").GetString();
        using var duplicate = await CommitmentHttpRequests.CreateAsync(owner, $"{tenantId}", $"{programId}", new
        {
            service_id = serviceId,
            kind = "service_commitment",
            identifier = "SC-01",
            statement = "Management's draft service promise",
            context = "Not reviewed",
            source_reference = "Contract section 4",
        });
        using var missingService = await CommitmentHttpRequests.CreateAsync(owner, $"{tenantId}", $"{programId}", new
        {
            service_id = Guid.NewGuid(),
            kind = "system_requirement",
            identifier = "REQ-99",
            statement = "A requirement",
            context = "Draft",
            source_reference = "Policy section 1",
        });
        var otherProgramId = await CreateProgramAsync(owner, tenantId);
        using var wrongProgramService = await CommitmentHttpRequests.CreateAsync(owner, $"{tenantId}", $"{otherProgramId}", new
        {
            service_id = serviceId,
            kind = "system_requirement",
            identifier = "REQ-98",
            statement = "Another requirement",
            context = "Draft",
            source_reference = "Policy section 2",
        });
        var first = await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/commitment-drafts/{draftId}?program_id={programId}", 1);
        using var revised = await CommitmentHttpRequests.ReviseAsync(owner, $"{tenantId}", $"{programId}", $"{draftId}", new
        {
            expected_revision = 1,
            statement = "Revised draft promise",
            context = "Still unreviewed",
            source_reference = "Contract section 5",
        });
        using var stale = await CommitmentHttpRequests.ReviseAsync(owner, $"{tenantId}", $"{programId}", $"{draftId}", new
        {
            expected_revision = 1,
            statement = "Stale draft",
            context = "",
            source_reference = "Contract section 6",
        });
        var second = await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/commitment-drafts/{draftId}?program_id={programId}", 2);
        using var historical = await owner.ForTenant(tenantId).GetAsync($"/v1/commitment-draft-revision?program_id={programId}&draft_id={draftId}&revision=1", Xunit.TestContext.Current.CancellationToken);
        var firstHistory = await WaitForHistoryPageAsync(owner.ForTenant(tenantId),
            $"/v1/commitment-drafts/{draftId}/revisions?program_id={programId}&limit=1&minimum_draft_revision=2");
        var historyCursor = firstHistory.NextCursor();
        Assert.NotNull(historyCursor);
        var secondHistory = await WaitForHistoryPageAsync(owner.ForTenant(tenantId),
            $"/v1/commitment-drafts/{draftId}/revisions?program_id={programId}&limit=1&cursor={Uri.EscapeDataString(historyCursor!)}");
        using var futureHistory = await owner.ForTenant(tenantId).GetAsync(
            $"/v1/commitment-drafts/{draftId}/revisions?program_id={programId}&minimum_draft_revision=3", Xunit.TestContext.Current.CancellationToken);
        using var invalidMinimumHistory = await owner.ForTenant(tenantId).GetAsync(
            $"/v1/commitment-drafts/{draftId}/revisions?program_id={programId}&minimum_draft_revision=0", Xunit.TestContext.Current.CancellationToken);
        using var malformedHistoryCursor = await owner.ForTenant(tenantId).GetAsync($"/v1/commitment-drafts/{draftId}/revisions?program_id={programId}&cursor=not-a-cursor", Xunit.TestContext.Current.CancellationToken);
        using var otherProgram = await owner.ForTenant(tenantId).GetAsync($"/v1/commitment-drafts/{draftId}?program_id={Guid.NewGuid()}", Xunit.TestContext.Current.CancellationToken);
        using var otherProgramHistory = await owner.ForTenant(tenantId).GetAsync($"/v1/commitment-drafts/{draftId}/revisions?program_id={otherProgramId}", Xunit.TestContext.Current.CancellationToken);
        var (otherTenantId, otherTenantProgramId, _) = await CreateServiceAsync(owner);
        using var crossTenantRead = await owner.ForTenant(otherTenantId).GetAsync($"/v1/commitment-drafts/{draftId}?program_id={otherTenantProgramId}", Xunit.TestContext.Current.CancellationToken);
        using var crossTenantHistory = await owner.ForTenant(otherTenantId).GetAsync($"/v1/commitment-drafts/{draftId}/revisions?program_id={otherTenantProgramId}", Xunit.TestContext.Current.CancellationToken);
        using var outsiderRead = await outsider.ForTenant(tenantId).GetAsync($"/v1/commitment-drafts/{draftId}?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
        using var outsiderList = await outsider.ForTenant(tenantId).GetAsync($"/v1/commitment-drafts?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
        using var outsiderHistory = await outsider.ForTenant(tenantId).GetAsync($"/v1/commitment-drafts/{draftId}/revisions?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
        using var outsiderWrite = await CommitmentHttpRequests.ReviseAsync(outsider, $"{tenantId}", $"{programId}", $"{draftId}", new
        {
            expected_revision = 2,
            statement = "Unauthorized",
            context = "",
            source_reference = "Other",
        });
        await using (var mcp = await McpScenario.ConnectAsync(owner,
                         new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
        {
            foreach (var kind in new[] { "system_requirement", "user_entity_responsibility",
                         "subservice_responsibility" })
            {
                var arguments = new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantId,
                    ["program_id"] = programId,
                    ["service_id"] = serviceId,
                    ["kind"] = kind,
                    ["draft_id"] = DraftId(tenantId, programId, kind, $"{kind.ToUpperInvariant()}-01"),
                    ["identifier"] = $"{kind.ToUpperInvariant()}-01",
                    ["statement"] = $"Draft {kind}",
                    ["context"] = "Not reviewed",
                    ["source_reference"] = "Management note",
                };
                if (kind == "subservice_responsibility")
                    arguments["provider_id"] = providerId;
                _ = await mcp.When("bdgrz.commitment.draft.create", arguments, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            }
            _ = await mcp.When("bdgrz.commitment.draft.revise", new Dictionary<string, object?>
            {
                ["command_id"] = Guid.NewGuid(),
                ["tenant_id"] = tenantId,
                ["program_id"] = programId,
                ["draft_id"] = draftId,
                ["expected_revision"] = 2,
                ["statement"] = "MCP revised draft promise",
                ["context"] = "Still unreviewed",
                ["source_reference"] = "Contract section 5",
            }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            _ = await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/commitment-drafts/{draftId}?program_id={programId}", 3);
            _ = await WaitForHistoryPageAsync(owner.ForTenant(tenantId),
                $"/v1/commitment-drafts/{draftId}/revisions?program_id={programId}&minimum_draft_revision=3");
            _ = await WaitForListCountAsync(owner.ForTenant(tenantId), $"/v1/commitment-drafts?program_id={programId}", 4);
            _ = await mcp.When("bdgrz.commitment.draft.get", new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId,
                ["program_id"] = programId,
                ["draft_id"] = draftId,
            }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            _ = await mcp.When("bdgrz.commitment.draft.revision.get",
                new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantId,
                    ["program_id"] = programId,
                    ["draft_id"] = draftId,
                    ["revision"] = 1,
                }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            _ = await mcp.When("bdgrz.commitment.draft.revision.list",
                new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantId,
                    ["program_id"] = programId,
                    ["draft_id"] = draftId,
                    ["limit"] = 1,
                    ["minimum_draft_revision"] = 2,
                }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            var futureHistoryMcp = await mcp.When("bdgrz.commitment.draft.revision.list",
                new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantId,
                    ["program_id"] = programId,
                    ["draft_id"] = draftId,
                    ["minimum_draft_revision"] = 4,
                }, Xunit.TestContext.Current.CancellationToken).ExpectFailure("Conflict");
            Assert.True(Assert.IsType<JsonElement>(futureHistoryMcp.Error)
                .GetProperty("isTransient").GetBoolean());
            var invalidMinimumHistoryMcp = await mcp.When("bdgrz.commitment.draft.revision.list",
                new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantId,
                    ["program_id"] = programId,
                    ["draft_id"] = draftId,
                    ["minimum_draft_revision"] = 0,
                }, Xunit.TestContext.Current.CancellationToken).ExpectFailure("Validation");
            Assert.False(Assert.IsType<JsonElement>(invalidMinimumHistoryMcp.Error)
                .GetProperty("isTransient").GetBoolean());
            _ = await mcp.When("bdgrz.commitment.draft.list", new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId,
                ["program_id"] = programId,
            }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
        }
        await using (var mcp = await McpScenario.ConnectAsync(outsider,
                         new Uri(outsider.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
        {
            _ = await mcp.When("bdgrz.commitment.draft.get", new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId,
                ["program_id"] = programId,
                ["draft_id"] = draftId,
            }, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
            _ = await mcp.When("bdgrz.commitment.draft.create",
                new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantId,
                    ["program_id"] = programId,
                    ["service_id"] = serviceId,
                    ["kind"] = "service_commitment",
                    ["draft_id"] = DraftId(tenantId, programId, "service_commitment", "NO-ACCESS"),
                    ["identifier"] = "NO-ACCESS",
                    ["statement"] = "Unauthorized",
                    ["context"] = "",
                    ["source_reference"] = "Other",
                }, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
            _ = await mcp.When("bdgrz.commitment.draft.revision.list",
                new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantId,
                    ["program_id"] = programId,
                    ["draft_id"] = draftId,
                }, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
        }
        using var listedResponse = await owner.ForTenant(tenantId).GetAsync($"/v1/commitment-drafts?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
        var listed = await ReadAsync(listedResponse);
        using var firstPageResponse = await owner.ForTenant(tenantId).GetAsync($"/v1/commitment-drafts?program_id={programId}&limit=1", Xunit.TestContext.Current.CancellationToken);
        var firstPage = await ReadAsync(firstPageResponse);
        var cursor = firstPage.NextCursor();
        Assert.NotNull(cursor);
        using var malformedCursor = await owner.ForTenant(tenantId).GetAsync($"/v1/commitment-drafts?program_id={programId}&cursor=not-a-cursor", Xunit.TestContext.Current.CancellationToken);
        using var invalidLimit = await owner.ForTenant(tenantId).GetAsync($"/v1/commitment-drafts?program_id={programId}&limit=201", Xunit.TestContext.Current.CancellationToken);
        using var crossProgramCursor = await owner.ForTenant(tenantId).GetAsync($"/v1/commitment-drafts?program_id={otherProgramId}&cursor={Uri.EscapeDataString(cursor)}", Xunit.TestContext.Current.CancellationToken);
        using var oversized = await CommitmentHttpRequests.CreateAsync(owner, $"{tenantId}", $"{programId}", new
        {
            service_id = serviceId,
            kind = "service_commitment",
            identifier = "OVERSIZED-01",
            statement = new string('界', 16000),
            context = new string('界', 16000),
            source_reference = "Management note",
        });
        var draftEvents = new List<DomainEvent>();
        var store = factory.Services.GetRequiredService<IEventStore>();
        await foreach (var record in store.ReadAsync(
                           EventStreamPattern.ForPattern(tenantId.ToString(),
                               "commitment-drafts"), EventCursor.Start,
                           CancellationToken.None))
            draftEvents.Add(record.Event);
        using var openApiResponse = await owner.GetAsync("/openapi/v1.json", TestContext.Current.CancellationToken);
        var openApi = await ReadAsync(openApiResponse);

        // Assert
        Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingService.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, wrongProgramService.StatusCode);
        Assert.Equal("draft", first.GetProperty("status").GetString());
        Assert.Equal("unverified", first.GetProperty("source_resolution").GetString());
        Assert.Equal("unresolved", first.GetProperty("applicability_resolution").GetString());
        Assert.Equal(HttpStatusCode.OK, revised.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("Revised draft promise", second.GetProperty("statement").GetString());
        Assert.Equal("Contract section 4", (await ReadAsync(historical))
            .GetProperty("source_reference").GetString());
        Assert.Equal([1L], firstHistory.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("revision").GetInt64()));
        Assert.Equal("Management's draft service promise", firstHistory.GetProperty("items")[0]
            .GetProperty("statement").GetString());
        Assert.Equal([2L], secondHistory.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("revision").GetInt64()));
        Assert.Equal("Revised draft promise", secondHistory.GetProperty("items")[0]
            .GetProperty("statement").GetString());
        Assert.Equal(HttpStatusCode.Conflict, futureHistory.StatusCode);
        Assert.Equal("true", futureHistory.Headers.GetValues("Portia-Transient").Single());
        Assert.Equal(HttpStatusCode.BadRequest, invalidMinimumHistory.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, malformedHistoryCursor.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherProgram.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherProgramHistory.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, crossTenantRead.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, crossTenantHistory.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, outsiderRead.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, outsiderList.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, outsiderHistory.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, outsiderWrite.StatusCode);
        Assert.Equal(4, listed.GetProperty("items").GetArrayLength());
        Assert.Equal(HttpStatusCode.BadRequest, malformedCursor.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidLimit.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, crossProgramCursor.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, oversized.StatusCode);
        Assert.Equal(6, draftEvents.Count);
        var collection = openApi.GetProperty("paths").GetProperty(
            "/v1/commitment-drafts");
        Assert.False(collection.TryGetProperty("post", out _));
        Assert.True(collection.TryGetProperty("get", out _));
        var createOperation = openApi.GetProperty("paths").GetProperty(
            "/v1/commitment-drafts/{draft_id}").GetProperty("put");
        Assert.True(createOperation.GetProperty("requestBody")
            .GetProperty("content").GetProperty("application/json").GetProperty("schema")
            .GetProperty("properties").TryGetProperty("source_reference", out _));
        var historyOperation = openApi.GetProperty("paths").GetProperty(
                "/v1/commitment-drafts/{draft_id}/revisions")
            .GetProperty("get");
        Assert.True(historyOperation.GetProperty("responses").TryGetProperty("200", out _));
        Assert.True(historyOperation.GetProperty("responses").TryGetProperty("400", out _));
        foreach (var name in new[] { "limit", "cursor", "minimum_draft_revision" })
            Assert.Contains(historyOperation.GetProperty("parameters").EnumerateArray(), parameter =>
                parameter.GetProperty("name").GetString() == name &&
                parameter.GetProperty("in").GetString() == "query");
        using var otherDraft = await CommitmentHttpRequests.CreateAsync(owner, $"{tenantId}", $"{programId}", new
        {
            service_id = serviceId,
            kind = "system_requirement",
            identifier = "REQ-03",
            statement = "Another immutable history",
            context = "Not reviewed",
            source_reference = "Management note",
        });
        Assert.Equal(HttpStatusCode.OK, otherDraft.StatusCode);
        var otherDraftId = (await ReadAsync(otherDraft)).GetProperty("draft_id").GetString();
        _ = await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/commitment-drafts/{otherDraftId}?program_id={programId}", 1);
        _ = await WaitForHistoryPageAsync(owner.ForTenant(tenantId),
            $"/v1/commitment-drafts/{otherDraftId}/revisions?program_id={programId}&minimum_draft_revision=1");
        using var crossDraftHistoryCursor = await owner.ForTenant(tenantId).GetAsync(
            $"/v1/commitment-drafts/{otherDraftId}/revisions?program_id={programId}&cursor={Uri.EscapeDataString(historyCursor!)}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, crossDraftHistoryCursor.StatusCode);
    }

    [Fact]
    public async Task ShouldRecoverProjectionGivenSplitWorkerRestart()
    {
        // Arrange
        var applicationName = $"compliance-commitment-split-{Guid.NewGuid():N}";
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
            $"commitment-split-owner-{Guid.NewGuid():N}@example.com");
        var (tenantId, programId, serviceId) = await CreateServiceAsync(owner);
        await worker.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);

        // Act
        using var created = await CommitmentHttpRequests.CreateAsync(owner, $"{tenantId}", $"{programId}", new
        {
            service_id = serviceId,
            kind = "service_commitment",
            identifier = "SC-02",
            statement = "Draft",
            context = "",
            source_reference = "Management note",
        });
        var draftId = (await ReadAsync(created)).GetProperty("draft_id").GetString();
        using var lagged = await owner.ForTenant(tenantId).GetAsync($"/v1/commitment-drafts/{draftId}?program_id={programId}&minimum_revision=1", Xunit.TestContext.Current.CancellationToken);
        using var laggedList = await owner.ForTenant(tenantId).GetAsync($"/v1/commitment-drafts?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
        using var laggedHistory = await owner.ForTenant(tenantId).GetAsync(
            $"/v1/commitment-drafts/{draftId}/revisions?program_id={programId}&minimum_draft_revision=1", Xunit.TestContext.Current.CancellationToken);
        using var restarted = BuildWorker(applicationName);
        await restarted.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        try
        {
            var projected = await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/commitment-drafts/{draftId}?program_id={programId}", 1);
            using var exact = await owner.ForTenant(tenantId).GetAsync($"/v1/commitment-draft-revision?program_id={programId}&draft_id={draftId}&revision=1", Xunit.TestContext.Current.CancellationToken);
            var history = await WaitForHistoryPageAsync(owner.ForTenant(tenantId),
                $"/v1/commitment-drafts/{draftId}/revisions?program_id={programId}&minimum_draft_revision=1");

            // Assert
            Assert.Equal(HttpStatusCode.OK, created.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, lagged.StatusCode);
            Assert.Equal("true", lagged.Headers.GetValues("Portia-Transient").Single());
            Assert.Equal(HttpStatusCode.Conflict, laggedList.StatusCode);
            Assert.Equal("true", laggedList.Headers.GetValues("Portia-Transient").Single());
            Assert.Equal(HttpStatusCode.Conflict, laggedHistory.StatusCode);
            Assert.Equal("true", laggedHistory.Headers.GetValues("Portia-Transient").Single());
            Assert.Equal("draft", projected.GetProperty("status").GetString());
            Assert.Equal(HttpStatusCode.OK, exact.StatusCode);
            Assert.Equal([1L], history.GetProperty("items").EnumerateArray()
                .Select(item => item.GetProperty("revision").GetInt64()));
            await restarted.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            using var revised = await CommitmentHttpRequests.ReviseAsync(owner, $"{tenantId}", $"{programId}", $"{draftId}", new
            {
                expected_revision = 1,
                statement = "Revised while the worker is stopped",
                context = "Still unreviewed",
                source_reference = "Management note",
            });
            using var staleHistory = await owner.ForTenant(tenantId).GetAsync(
                $"/v1/commitment-drafts/{draftId}/revisions?program_id={programId}&minimum_draft_revision=2", Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, revised.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, staleHistory.StatusCode);
            Assert.Equal("true", staleHistory.Headers.GetValues("Portia-Transient").Single());
            using var resumed = BuildWorker(applicationName);
            await resumed.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            try
            {
                var recoveredHistory = await WaitForHistoryPageAsync(owner.ForTenant(tenantId),
                    $"/v1/commitment-drafts/{draftId}/revisions?program_id={programId}&minimum_draft_revision=2");
                Assert.Equal([1L, 2L], recoveredHistory.GetProperty("items").EnumerateArray()
                    .Select(item => item.GetProperty("revision").GetInt64()));
                Assert.Equal("Draft", recoveredHistory.GetProperty("items")[0]
                    .GetProperty("statement").GetString());
                Assert.Equal("Revised while the worker is stopped", recoveredHistory
                    .GetProperty("items")[1].GetProperty("statement").GetString());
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

    [Fact]
    public async Task ShouldPreviewImpactAndDenySelfReviewGivenAuthorOnlyTenant()
    {
        // Arrange
        await using var factory = E2EAppFactory.Create(broker);
        using var owner = factory.CreateClient();
        using var outsider = factory.CreateClient();
        await TenantInvitationTestSupport.LoginAsync(owner,
            $"commitment-reviewer-{Guid.NewGuid():N}@example.com");
        await TenantInvitationTestSupport.LoginAsync(outsider,
            $"commitment-review-outsider-{Guid.NewGuid():N}@example.com");
        var (tenantId, programId, serviceId) = await CreateServiceAsync(owner);
        using var created = await CommitmentHttpRequests.CreateAsync(owner, $"{tenantId}", $"{programId}", new
        {
            service_id = serviceId,
            kind = "user_entity_responsibility",
            identifier = "CUEC-01",
            statement = "Customers restrict administrator access",
            context = "Carve-out",
            source_reference = "MSA 4.1",
        });
        var draftId = (await ReadAsync(created)).GetProperty("draft_id").GetString();
        _ = await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/commitment-drafts/{draftId}?program_id={programId}", 1);

        // Act
        using var preview = await owner.ForTenant(tenantId).GetAsync($"/v1/commitment-drafts/{draftId}/impact-preview?program_id={programId}&expected_revision=1", Xunit.TestContext.Current.CancellationToken);
        var previewBody = await ReadAsync(preview);
        using var selfReview = await CommitmentHttpRequests.DecideAsync(owner, $"{tenantId}", $"{programId}", $"{draftId}", "reviews", new
        {
            expected_revision = 1,
            outcome = "accept",
            rationale = "Self-verified",
            owner_reference = "Customer IT",
            applicability = "applicable",
            interpretation = "supported",
            source_verified_reference = "MSA 4.1",
            source_evidence = "Signed MSA v3, section 4.1",
        });
        using var unreviewedApproval = await CommitmentHttpRequests.DecideAsync(owner, $"{tenantId}", $"{programId}", $"{draftId}", "approvals", new
        {
            expected_revision = 1,
            accepted_review_decision_id = Guid.NewGuid(),
            effective_from = "2027-01-01",
            rationale = "Approve without review",
            impact_digest = previewBody.GetProperty("digest").GetString(),
        });
        using var versions = await owner.ForTenant(tenantId).GetAsync($"/v1/commitment-drafts/{draftId}/versions?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
        using var effective = await owner.ForTenant(tenantId).GetAsync($"/v1/commitment-drafts/{draftId}/effective-version?program_id={programId}&effective_on=2027-06-01", Xunit.TestContext.Current.CancellationToken);
        using var outsiderPreview = await outsider.ForTenant(tenantId).GetAsync($"/v1/commitment-drafts/{draftId}/impact-preview?program_id={programId}&expected_revision=1", Xunit.TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        Assert.True(previewBody.GetProperty("complete").GetBoolean());
        Assert.Equal(HttpStatusCode.Forbidden, selfReview.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, unreviewedApproval.StatusCode);
        Assert.Equal(4, previewBody.GetProperty("unlinked_contexts").GetArrayLength());
        Assert.Equal(HttpStatusCode.OK, versions.StatusCode);
        Assert.Equal(0, (await ReadAsync(versions)).GetProperty("items").GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, effective.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, outsiderPreview.StatusCode);
    }

    static string DraftId(Guid tenantId, Guid programId, string kind, string identifier) =>
        CommitmentDraft.IdFor(Uuid.Parse(tenantId.ToString(), CultureInfo.InvariantCulture),
            Uuid.Parse(programId.ToString(), CultureInfo.InvariantCulture), kind, identifier).ToString();

    static async Task<(Guid TenantId, Guid ProgramId, Guid ServiceId)> CreateServiceAsync(
        HttpClient owner)
    {
        using var tenant = await owner.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
        {
            name = "Commitment draft tenant",
            slug = $"commitment-{Guid.NewGuid():N}"[..24],
        });
        Assert.Equal(HttpStatusCode.Created, tenant.StatusCode);
        var tenantId = Guid.Parse((await ReadAsync(tenant)).GetProperty("tenant_id").GetString()!);
        var programId = await CreateProgramAsync(owner, tenantId);
        using var service = await owner.ForTenant(tenantId).PutAsJsonAsync(
            $"/v1/client-services/{Uuid.CreateVersion4()}", new
            {
                program_id = programId,
                name = "Client service",
                purpose = "Provide the contracted service",
                owner_reference = "Operations",
            });
        Assert.Equal(HttpStatusCode.OK, service.StatusCode);
        var serviceId = Guid.Parse((await ReadAsync(service)).GetProperty("service_id").GetString()!);
        return (tenantId, programId, serviceId);
    }

    static async Task<Guid> CreateSubserviceProviderAsync(HttpClient owner, Guid tenantId)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            var providerId = Guid.NewGuid();
            using var provider = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/providers/{providerId}", new
            {
                content = new
                {
                    name = "Commitment subservice provider",
                    provider_kind = "vendor",
                    materiality = "material",
                    materiality_basis = CustomerDataBasis,
                    materiality_rationale = "Processes customer data",
                    subservice = true,
                    boundary_treatment = "carve_out",
                },
            });
            if (provider.StatusCode == HttpStatusCode.Accepted)
                return providerId;
            Assert.True(provider.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                await provider.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }
        throw new TimeoutException("The subservice provider was not available to the CSOC draft.");
    }

    static async Task<Guid> CreateProgramAsync(HttpClient owner, Guid tenantId)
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
                return Guid.Parse((await ReadAsync(program)).GetProperty("program_id").GetString()!);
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
        throw new TimeoutException("The commitment draft projection did not catch up.");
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
        throw new TimeoutException("The commitment draft history projection did not catch up.");
    }

    static async Task<JsonElement> WaitForListCountAsync(TenantHttpClient client, string path,
        int count)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync(path);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                var list = await ReadAsync(response);
                if (list.GetProperty("items").GetArrayLength() == count)
                    return list;
            }
            else
                Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            await Task.Delay(250);
        }
        throw new TimeoutException("The commitment draft list projection did not catch up.");
    }

    static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        (await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync()))
        .RootElement.Clone();
}
