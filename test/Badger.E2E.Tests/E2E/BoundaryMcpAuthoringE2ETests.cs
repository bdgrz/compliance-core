using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Cntryl.Fitz;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Services;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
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
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger;
using Badger.Features.Boundaries.Events;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class BoundaryMcpAuthoringE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldCreateReadAndReviseBoundaryThroughMcpGivenStandaloneOrSplitHost(
        bool splitHosts)
    {
        // Arrange
        var applicationName = $"compliance-boundary-mcp-{Guid.NewGuid():N}";
        var worker = splitHosts ? BuildWorker(applicationName) : null;
        try
        {
            if (worker is not null)
                await worker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            await using var factory = E2EAppFactory.Create(broker, applicationName);
            var priorMode = TestHostMode.Current;
            HttpClient ownerClient;
            try
            {
                TestHostMode.Set(splitHosts ? "api" : "in-process");
                ownerClient = factory.CreateClient();
            }
            finally
            {
                TestHostMode.Set(priorMode);
            }

            using var owner = ownerClient;
            await TenantInvitationTestSupport.LoginAsync(owner,
                $"boundary-mcp-owner-{Guid.NewGuid():N}@example.com");
            using var tenantResponse = await owner.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
            {
                name = "Boundary MCP authoring",
                slug = $"boundary-mcp-{Guid.NewGuid():N}"[..24],
            }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Created, tenantResponse.StatusCode);
            using var tenantDocument = JsonDocument.Parse(
                await tenantResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            var tenantId = tenantDocument.RootElement.GetProperty("tenant_id").GetString()!;
            await TeamAuthorityE2ESupport.WaitForFounderAdministrationAsync(owner, tenantId);

            var plan = new
            {
                target_readiness_date = "2027-01-31",
                target_type_i_as_of_date = "2027-03-31",
                target_type_ii_start_date = "2027-04-01",
                target_type_ii_end_date = "2028-03-31",
                readiness_advisor = "Advisor",
                audit_firm = (string?)null,
            };
            var programId = await CreateProgramWhenReadyAsync(owner.ForTenant(tenantId), "/v1/programs", plan);
            await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/programs/{programId}", 1);
            await using var mcp = await McpScenario.ConnectAsync(owner,
                new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);
            var entryId = Guid.NewGuid().ToString("D");
            var initialContent = Content("The customer service is in scope.", entryId);
            var revisedContent = Content("The customer service and provider are in scope.", entryId);

            // Act: author and read the exact draft through the machine-facing contract.
            var created = await mcp.When("bdgrz.boundary.create",
                new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantId,
                    ["program_id"] = programId,
                    ["content"] = initialContent,
                }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            var registration = Assert.IsType<JsonElement>(created.StructuredJson)
                .GetProperty("result");
            var boundaryId = registration.GetProperty("boundary_id").GetString()!;
            var draftVersionId = registration.GetProperty("draft_version_id").GetString()!;
            await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/boundaries/{boundaryId}", 1);
            var getInput = new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId,
                ["boundary_id"] = boundaryId,
                ["minimum_revision"] = 1,
            };
            var firstRead = await mcp.When("bdgrz.boundary.get", getInput, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            var firstDraft = Assert.IsType<JsonElement>(firstRead.StructuredJson)
                .GetProperty("result").GetProperty("draft");
            Assert.Equal(draftVersionId, firstDraft.GetProperty("version_id").GetString());
            Assert.Equal(1, firstDraft.GetProperty("revision").GetInt64());
            Assert.Equal("The customer service is in scope.",
                firstDraft.GetProperty("content").GetProperty("statement").GetString());

            var reviseInput = new Dictionary<string, object?>
            {
                ["command_id"] = Uuid.CreateVersion4().ToString(),
                ["tenant_id"] = tenantId,
                ["boundary_id"] = boundaryId,
                ["draft_version_id"] = draftVersionId,
                ["expected_revision"] = 1,
                ["content"] = revisedContent,
            };

            // Hold the exact boundary stream so this MCP edit loses a real broker
            // session race. Once released, the same edit must append exactly once.
            await using var blockingClient = await CreateFitzClientAsync(broker.WebSocketEndpoint);
            await using var blocker = await blockingClient.Stream.BeginAsync(
                new EventStreamAddress(tenantId, "boundaries", boundaryId).ToString(),
                ct: Xunit.TestContext.Current.CancellationToken);
            var contended = await mcp.When("bdgrz.boundary.draft.revise", reviseInput, Xunit.TestContext.Current.CancellationToken);
            var conflict = Assert.IsType<JsonElement>(contended.Error);
            Assert.True(contended.IsError);
            Assert.Equal("Conflict", conflict.GetProperty("kind").GetString());
            Assert.True(conflict.GetProperty("isTransient").GetBoolean());
            await blocker.RollbackAsync(TestContext.Current.CancellationToken);

            _ = await mcp.When("bdgrz.boundary.draft.revise", reviseInput, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/boundaries/{boundaryId}", 2);
            getInput["minimum_revision"] = 2;
            var revisedRead = await mcp.When("bdgrz.boundary.get", getInput, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            var revisedDraft = Assert.IsType<JsonElement>(revisedRead.StructuredJson)
                .GetProperty("result").GetProperty("draft");

            // Assert: the revision and content changed once, and a stale edit is rejected.
            Assert.Equal(draftVersionId, revisedDraft.GetProperty("version_id").GetString());
            Assert.Equal(2, revisedDraft.GetProperty("revision").GetInt64());
            Assert.Equal("The customer service and provider are in scope.",
                revisedDraft.GetProperty("content").GetProperty("statement").GetString());
            reviseInput["command_id"] = Uuid.CreateVersion4().ToString();
            _ = await mcp.When("bdgrz.boundary.draft.revise", reviseInput, Xunit.TestContext.Current.CancellationToken)
                .ExpectFailure("Conflict");
            var finalRead = await mcp.When("bdgrz.boundary.get", getInput, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            Assert.Equal(2, Assert.IsType<JsonElement>(finalRead.StructuredJson)
                .GetProperty("result").GetProperty("draft").GetProperty("revision").GetInt64());
            await AssertExactBoundaryHistoryAsync(factory.Services.GetRequiredService<IEventStore>(),
                factory.Services.GetRequiredService<IImmutableContentStore>(), tenantId, boundaryId, revisedContentStatement:
                "The customer service and provider are in scope.");
        }
        finally
        {
            if (worker is not null)
            {
                await worker.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                worker.Dispose();
            }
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

    static async Task<string> CreateProgramWhenReadyAsync(TenantHttpClient owner, string path, object plan)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        string? lastResponse = null;
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.PutAsJsonAsync(path + $"/{Uuid.CreateVersion4()}",
                new { name = "MCP boundary program", plan });
            if (response.StatusCode == HttpStatusCode.OK)
            {
                using var document = JsonDocument.Parse(
                    await response.Content.ReadAsStringAsync());
                return document.RootElement.GetProperty("program_id").GetString()!;
            }
            lastResponse = $"{(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}";
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                lastResponse);
            await Task.Delay(250);
        }
        throw new TimeoutException($"Program creation did not become available: {lastResponse}");
    }

    static async Task WaitForRevisionAsync(TenantHttpClient owner, string path, long revision)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        string? lastResponse = null;
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.GetAsync($"{path}{(path.Contains('?') ? '&' : '?')}minimum_revision={revision}");
            if (response.StatusCode == HttpStatusCode.OK)
            {
                using var document = JsonDocument.Parse(
                    await response.Content.ReadAsStringAsync());
                if (document.RootElement.GetProperty("revision").GetInt64() >= revision)
                    return;
            }
            lastResponse = $"{(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}";
            Assert.True(response.StatusCode is HttpStatusCode.OK or HttpStatusCode.Conflict or
                HttpStatusCode.NotFound, lastResponse);
            await Task.Delay(250);
        }
        throw new TimeoutException($"{path} did not project revision {revision}: {lastResponse}");
    }

    static async Task<FitzClient> CreateFitzClientAsync(string endpoint)
    {
        var client = new FitzClient(new ClientConfig(new Uri(endpoint, UriKind.Absolute)) { Timeout = TimeSpan.FromSeconds(10) });
        try
        {
            await client.ConnectWhenReadyAsync(new ConnectWhenReadyOptions(TimeSpan.FromSeconds(15)));
            return client;
        }
        catch
        {
            await client.DisposeAsync();
            throw;
        }
    }

    static async Task AssertExactBoundaryHistoryAsync(IEventStore store, IImmutableContentStore content, string tenantId,
        string boundaryId, string revisedContentStatement)
    {
        var events = new List<DomainEvent>();
        await foreach (var record in store.ReadAsync(
                           EventStreamPattern.ForPattern(tenantId, "boundaries", boundaryId),
                           EventCursor.Start, CancellationToken.None))
        {
            events.Add(record.Event);
        }
        var revisedFact = Assert.IsType<BoundaryDraftRevised>(events[1]);
        var revisedBody = await BoundaryFactContent.ReadDraftAsync(content, revisedFact);
        Assert.Collection(events,
            created => Assert.IsType<BoundaryDraftCreated>(created),
            revision =>
            {
                var revised = Assert.IsType<BoundaryDraftRevised>(revision);
                Assert.Equal(2, revised.Revision);
                Assert.Equal(revisedContentStatement, revisedBody.Statement);
            });
    }

    static object Content(string statement, string entryId) => new
    {
        statement,
        engagement_stage = "readiness",
        trust_services_categories = new[] { "security" },
        entries = new[]
        {
            new
            {
                entry_id = entryId,
                kind = "question",
                subject_type = "service",
                subject = "Customer service",
                governed_record_id = (string?)null,
                owner_reference = "Compliance lead",
                rationale = "Confirm the provider before approval.",
                unresolved = true,
            },
        },
    };
}
