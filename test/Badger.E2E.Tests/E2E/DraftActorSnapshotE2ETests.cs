using Badger.Tests.Testing;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Badger;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Commitments.Events;
using Badger.Features.Controls.Events;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.Risks.Events;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class DraftActorSnapshotE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    sealed record Draft(string TenantId, string Collection, string Current,
        string History, string Exact, string Id, string IdKey, string StreamArea, string Tool,
        string HistoryTool);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldPreserveThreeDraftActorHistoriesGivenChangedDisplay(bool splitHosts)
    {
        // Arrange
        var applicationName = $"compliance-draft-actor-{Guid.NewGuid():N}";
        IHost? worker = null;
        if (splitHosts)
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
            worker = builder.Build();
            await worker.StartAsync(TestContext.Current.CancellationToken);
        }
        try
        {
            await using var factory = E2EAppFactory.Create(broker, applicationName);
            var previousMode = TestHostMode.Current;
            HttpClient owner;
            try
            {
                TestHostMode.Set(splitHosts ? "api" : "in-process");
                owner = factory.CreateClient();
            }
            finally
            {
                TestHostMode.Set(previousMode);
            }
            using (owner)
            {
                var firstEmail = $"draft-actor-first-{Guid.NewGuid():N}@example.com";
                var secondEmail = $"draft-actor-second-{Guid.NewGuid():N}@example.com";
                var userId = await TenantInvitationTestSupport.LoginAsync(owner, firstEmail);
                var (tenantId, programId) = await CreateProgramAsync(owner);
                var memberId = RbacIds.Member(
                    Uuid.Parse(tenantId, CultureInfo.InvariantCulture),
                    Uuid.Parse(userId, CultureInfo.InvariantCulture));
                var serviceId = await CreateServiceAsync(owner, tenantId, programId);
                var drafts = await CreateDraftsAsync(owner, tenantId, programId, serviceId);
                foreach (var draft in drafts)
                    AssertActor((await WaitForCurrentAsync(owner, draft, 1))
                        .GetProperty("last_changed_by"), memberId, firstEmail);

                // Act: a linked developer identity changes the session display but keeps
                // the same platform user and tenant member.
                Assert.Equal(userId, await TenantInvitationTestSupport.LoginAsync(owner, secondEmail));
                using (var controlRevision = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{drafts[0].Id}/draft", new
                {
                    program_id = programId,
                    expected_revision = 1,
                    command_id = Uuid.CreateVersion4(),
                    content = ControlContent("Monthly access review"),
                }, cancellationToken: TestContext.Current.CancellationToken))
                    Assert.Equal(HttpStatusCode.OK, controlRevision.StatusCode);
                using (var commitmentRevision = await CommitmentHttpRequests.ReviseAsync(owner, tenantId, programId,
                           drafts[1].Id,
                           new
                           {
                               expected_revision = 1,
                               statement = "Monthly service commitment",
                               context = "Draft context",
                               source_reference = "Contract section 5",
                           }))
                    Assert.Equal(HttpStatusCode.OK, commitmentRevision.StatusCode);
                using (var riskRevision = await RiskDraftHttpRequests.ReviseAsync(owner, tenantId, programId,
                           drafts[2].Id, new
                           {
                               expected_revision = 1,
                               title = "Provider outage",
                               scenario = "Extended provider outage",
                               potential_effect = "Requests cannot be processed",
                               source_note = "Management note",
                           }))
                    Assert.Equal(HttpStatusCode.OK, riskRevision.StatusCode);

                // Assert: current and immutable history use saved IDs and displays.
                await using var mcp = await McpScenario.ConnectAsync(owner,
                    new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);
                foreach (var draft in drafts)
                {
                    var current = await WaitForCurrentAsync(owner, draft, 2);
                    AssertActor(current.GetProperty("last_changed_by"), memberId, secondEmail);
                    using var listResponse = await owner.ForTenant(tenantId).GetAsync(draft.Collection, Xunit.TestContext.Current.CancellationToken);
                    Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
                    var listed = (await ReadJsonAsync(listResponse)).GetProperty("items");
                    AssertActor(Assert.Single(listed.EnumerateArray(),
                        item => item.GetProperty(draft.IdKey).GetString() == draft.Id)
                        .GetProperty("last_changed_by"), memberId, secondEmail);
                    var history = await WaitForHistoryAsync(owner, draft, 2);
                    AssertActor(history[0].GetProperty("actor"), memberId, firstEmail);
                    AssertActor(history[1].GetProperty("actor"), memberId, secondEmail);
                    for (var revision = 1; revision <= 2; revision++)
                    {
                        using var exactResponse = await owner.ForTenant(tenantId).GetAsync(
                            $"{draft.Exact}&revision={revision}", Xunit.TestContext.Current.CancellationToken);
                        Assert.Equal(HttpStatusCode.OK, exactResponse.StatusCode);
                        AssertActor((await ReadJsonAsync(exactResponse)).GetProperty("actor"),
                            memberId, revision == 1 ? firstEmail : secondEmail);
                    }

                    var input = new Dictionary<string, object?>
                    {
                        ["tenant_id"] = tenantId,
                        ["program_id"] = programId,
                        [draft.IdKey] = draft.Id,
                    };
                    var mcpCurrent = await ReadMcpResultAsync(mcp, draft.Tool + ".get", input);
                    AssertActor(mcpCurrent.GetProperty("last_changed_by"), memberId, secondEmail);
                    var mcpList = (await ReadMcpResultAsync(mcp, draft.Tool + ".list",
                        new Dictionary<string, object?>
                        {
                            ["tenant_id"] = tenantId,
                            ["program_id"] = programId,
                        })).GetProperty("items");
                    AssertActor(Assert.Single(mcpList.EnumerateArray(),
                        item => item.GetProperty(draft.IdKey).GetString() == draft.Id)
                        .GetProperty("last_changed_by"), memberId, secondEmail);
                    var mcpHistory = (await ReadMcpResultAsync(mcp, draft.HistoryTool, input))
                        .GetProperty("items");
                    Assert.Equal(2, mcpHistory.GetArrayLength());
                    AssertActor(mcpHistory[0].GetProperty("actor"), memberId, firstEmail);
                    AssertActor(mcpHistory[1].GetProperty("actor"), memberId, secondEmail);
                    var exactInput = new Dictionary<string, object?>(input) { ["revision"] = 1 };
                    var mcpExact = await ReadMcpResultAsync(mcp,
                        draft.Tool + ".revision.get", exactInput);
                    AssertActor(mcpExact.GetProperty("actor"), memberId, firstEmail);

                    var stored = new List<DomainEvent>();
                    await foreach (var record in factory.Services.GetRequiredService<IEventStore>()
                                       .ReadAsync(new EventStreamAddress(tenantId,
                                               draft.StreamArea, draft.Id), 0,
                                           CancellationToken.None))
                        stored.Add(record.Event);
                    Assert.Equal(2, stored.Count);
                    Assert.Equal(ActorReference.ForMember(memberId, firstEmail),
                        StoredActor(stored[0]));
                    Assert.Equal(ActorReference.ForMember(memberId, secondEmail),
                        StoredActor(stored[1]));
                }
            }
        }
        finally
        {
            if (worker is not null)
            {
                await worker.StopAsync(TestContext.Current.CancellationToken);
                worker.Dispose();
            }
        }
    }

    static async Task<(string TenantId, string ProgramId)> CreateProgramAsync(HttpClient owner)
    {
        using var tenantResponse = await owner.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
        {
            name = "Draft actor tenant",
            slug = $"draft-actor-{Guid.NewGuid():N}"[..24],
        });
        Assert.Equal(HttpStatusCode.Created, tenantResponse.StatusCode);
        var tenantId = (await ReadJsonAsync(tenantResponse)).GetProperty("tenant_id")
            .GetString()!;
        await TeamAuthorityE2ESupport.WaitForFounderAdministrationAsync(owner, tenantId);
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/programs/{Uuid.CreateVersion4()}", new
            {
                name = "Draft actor program",
                plan = new
                {
                    target_readiness_date = "2027-01-31",
                    target_type_i_as_of_date = "2027-03-31",
                    target_type_ii_start_date = "2027-04-01",
                    target_type_ii_end_date = "2028-03-31",
                    readiness_advisor = "Advisor",
                    audit_firm = (string?)null,
                },
            });
            if (response.StatusCode == HttpStatusCode.OK)
                return (tenantId, (await ReadJsonAsync(response)).GetProperty("program_id")
                    .GetString()!);
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                await response.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }
        throw new TimeoutException("Program management did not become available.");
    }

    static async Task<string> CreateServiceAsync(HttpClient owner, string tenantId,
        string programId)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/client-services/{Uuid.CreateVersion4()}", new
            {
                program_id = programId,
                name = "Payroll",
                purpose = "Process payroll",
                owner_reference = "Operations",
            });
            if (response.StatusCode == HttpStatusCode.OK)
                return (await ReadJsonAsync(response)).GetProperty("service_id").GetString()!;
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                await response.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }
        throw new TimeoutException("Service management did not become available.");
    }

    static async Task<Draft[]> CreateDraftsAsync(HttpClient owner, string tenantId,
        string programId, string serviceId)
    {
        var program = $"program_id={programId}";
        using var controlResponse = await owner.ForTenant(tenantId).PutAsJsonAsync("/v1/controls/AC-01", new
        {
            program_id = programId,
            content = ControlContent("Quarterly access review"),
        });
        using var commitmentResponse = await CommitmentHttpRequests.CreateAsync(owner, tenantId, programId, new
        {
            service_id = serviceId,
            kind = "service_commitment",
            identifier = "SC-01",
            statement = "Quarterly service commitment",
            context = "Draft context",
            source_reference = "Contract section 4",
        });
        using var riskResponse = await RiskDraftHttpRequests.CreateAsync(owner, tenantId, programId, new
        {
            identifier = "R-01",
            title = "Provider outage",
            scenario = "Provider becomes unavailable",
            potential_effect = "Requests cannot be processed",
            source_note = "Management note",
        });
        foreach (var response in new[] { controlResponse, commitmentResponse, riskResponse })
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var controlId = (await ReadJsonAsync(controlResponse)).GetProperty("control_id")
            .GetString()!;
        var commitmentId = (await ReadJsonAsync(commitmentResponse)).GetProperty("draft_id")
            .GetString()!;
        var riskId = (await ReadJsonAsync(riskResponse)).GetProperty("risk_id")
            .GetString()!;
        return
        [
            new Draft(tenantId, $"/v1/controls?{program}",
                $"/v1/controls/{controlId}/draft?{program}",
                $"/v1/controls/{controlId}/draft-revisions?{program}",
                $"/v1/control-draft-revision?{program}&control_id={controlId}", controlId, "control_id",
                "controls", "bdgrz.control.draft", "bdgrz.control.draft.revisions.list"),
            new Draft(tenantId, $"/v1/commitment-drafts?{program}",
                $"/v1/commitment-drafts/{commitmentId}?{program}",
                $"/v1/commitment-drafts/{commitmentId}/revisions?{program}",
                $"/v1/commitment-draft-revision?{program}&draft_id={commitmentId}", commitmentId, "draft_id",
                "commitment-drafts", "bdgrz.commitment.draft", "bdgrz.commitment.draft.revision.list"),
            new Draft(tenantId, $"/v1/risks?{program}",
                $"/v1/risks/{riskId}/draft?{program}",
                $"/v1/risks/{riskId}/draft/revisions?{program}",
                $"/v1/risk-draft-revision?{program}&risk_id={riskId}", riskId, "risk_id",
                "risks", "bdgrz.risk.draft", "bdgrz.risk.draft.revisions.list"),
        ];
    }

    static object ControlContent(string title) => new
    {
        title,
        objective = "Review access",
        description = "Management reviews access",
        implementation_narrative = "The owner reviews the access list quarterly.",
        expected_evidence_descriptions = new[] { "Dated review record" },
    };

    static async Task<JsonElement> WaitForCurrentAsync(HttpClient owner, Draft draft,
        long revision)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(draft.TenantId).GetAsync(draft.Current);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                var current = await ReadJsonAsync(response);
                if (current.GetProperty("revision").GetInt64() == revision)
                    return current;
            }
            await Task.Delay(250);
        }
        throw new TimeoutException($"{draft.Tool} revision {revision} did not project.");
    }

    static async Task<JsonElement[]> WaitForHistoryAsync(HttpClient owner, Draft draft,
        int count)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(draft.TenantId).GetAsync(draft.History);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                var items = (await ReadJsonAsync(response)).GetProperty("items")
                    .EnumerateArray().ToArray();
                if (items.Length == count)
                    return items;
            }
            await Task.Delay(250);
        }
        throw new TimeoutException($"{draft.History} history did not reach {count} revisions.");
    }

    static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    static async Task<JsonElement> ReadMcpResultAsync(McpScenario mcp, string tool,
        Dictionary<string, object?> input)
    {
        var call = await mcp.When(tool, input).ExpectSuccess();
        return Assert.IsType<JsonElement>(call.StructuredJson).GetProperty("result");
    }

    static ActorReference? StoredActor(DomainEvent ev) => ev switch
    {
        ControlDraftCreated created => created.StoredActor,
        ControlDraftRevised revised => revised.StoredActor,
        CommitmentDraftCreated created => created.StoredActor,
        CommitmentDraftRevised revised => revised.StoredActor,
        RiskDraftCreated created => created.StoredActor,
        RiskDraftRevised revised => revised.StoredActor,
        _ => throw new InvalidOperationException($"Unexpected event {ev.GetType().Name}."),
    };

    static void AssertActor(JsonElement actor, Uuid memberId, string display)
    {
        Assert.Equal("member", actor.GetProperty("kind").GetString());
        Assert.Equal(memberId.ToString(), actor.GetProperty("id").GetString());
        Assert.Equal(display, actor.GetProperty("display").GetString());
    }
}
