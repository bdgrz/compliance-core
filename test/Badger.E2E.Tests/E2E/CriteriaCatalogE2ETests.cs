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
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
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
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Programs.Aggregates;
using Badger.Features.Programs.Events;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Handlers;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class CriteriaCatalogE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldReadCatalogAndSelectExactEditionGivenHostMode(bool splitHosts)
    {
        // Arrange
        var applicationName = $"compliance-criteria-{Guid.NewGuid():N}";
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
            var priorMode = TestHostMode.Current;
            HttpClient owner;
            try
            {
                TestHostMode.Set(splitHosts ? "api" : "in-process");
                owner = factory.CreateClient();
            }
            finally
            {
                TestHostMode.Set(priorMode);
            }
            using (owner)
            {
                await TenantInvitationTestSupport.LoginAsync(owner,
                    $"criteria-owner-{Guid.NewGuid():N}@example.com");
                using var tenantResponse = await owner.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
                {
                    name = "Criteria catalog",
                    slug = $"criteria-{Guid.NewGuid():N}"[..24],
                }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.Created, tenantResponse.StatusCode);
                var tenantId = (await ReadJsonAsync(tenantResponse)).GetProperty("tenant_id")
                    .GetString()!;
                var programId = await CreateProgramAsync(owner, tenantId);
                await WaitForProgramAsync(owner.ForTenant(tenantId), $"/v1/programs/{programId}", 1);
                await using var mcp = await McpScenario.ConnectAsync(owner,
                    new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);

                // Act: read the platform catalog through HTTP and MCP.
                var editions = await ReadJsonAsync(await owner.ForTenant(tenantId).GetAsync(
                    "/v1/criteria-catalog-editions", Xunit.TestContext.Current.CancellationToken));
                var edition = Assert.Single(editions.EnumerateArray());
                var editionId = edition.GetProperty("edition_id").GetString()!;
                var exactEdition = await ReadJsonAsync(await owner.ForTenant(tenantId).GetAsync($"/v1/criteria-catalog-editions/{editionId}", Xunit.TestContext.Current.CancellationToken));
                var entries = new List<JsonElement>();
                string? cursor = null;
                do
                {
                    var page = await ReadJsonAsync(await owner.ForTenant(tenantId).GetAsync($"/v1/criteria-catalog-editions/{editionId}/entries?limit=25" +
                        (cursor is null ? "" : "&cursor=" + cursor), Xunit.TestContext.Current.CancellationToken));
                    entries.AddRange(page.GetProperty("items").EnumerateArray());
                    cursor = page.NextCursor();
                } while (cursor is not null);
                var availability = await ReadJsonAsync(await owner.ForTenant(tenantId).GetAsync($"/v1/criteria-catalog-editions/{editionId}/entries?category=availability&kind=criterion", Xunit.TestContext.Current.CancellationToken));
                var focus = await ReadJsonAsync(await owner.ForTenant(tenantId).GetAsync($"/v1/criteria-catalog-editions/{editionId}/entries?parent_identifier=CC6.1&kind=point_of_focus", Xunit.TestContext.Current.CancellationToken));
                var criterion = await ReadJsonAsync(await owner.ForTenant(tenantId).GetAsync($"/v1/criteria-catalog-entries?edition_id={editionId}&identifier=CC6.1", Xunit.TestContext.Current.CancellationToken));
                using var missingEntry = await owner.ForTenant(tenantId).GetAsync($"/v1/criteria-catalog-entries?edition_id={editionId}&identifier=CC6.9", Xunit.TestContext.Current.CancellationToken);
                using var invalidFilter = await owner.ForTenant(tenantId).GetAsync($"/v1/criteria-catalog-editions/{editionId}/entries?category=governance", Xunit.TestContext.Current.CancellationToken);
                using var missingEdition = await owner.ForTenant(tenantId).GetAsync(
                    $"/v1/criteria-catalog-editions/{Uuid.CreateVersion4()}", Xunit.TestContext.Current.CancellationToken);
                var mcpEditions = await mcp.When("bdgrz.criteria.editions.list",
                    new Dictionary<string, object?> { ["tenant_id"] = tenantId }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
                var mcpEntries = await mcp.When("bdgrz.criteria.entries.list",
                    new Dictionary<string, object?>
                    {
                        ["tenant_id"] = tenantId,
                        ["edition_id"] = editionId,
                        ["category"] = "privacy",
                        ["kind"] = "criterion",
                        ["limit"] = 200,
                    }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
                var mcpEntry = await mcp.When("bdgrz.criteria.entry.get",
                    new Dictionary<string, object?>
                    {
                        ["tenant_id"] = tenantId,
                        ["edition_id"] = editionId,
                        ["identifier"] = "PI1.3",
                    }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();

                // Assert: the catalog is the exact seeded edition with original summaries only.
                Assert.Equal("2017_tsc_2022_pof", edition.GetProperty("edition_label").GetString());
                Assert.True(edition.GetProperty("is_complete").GetBoolean());
                Assert.Equal("identifiers_and_original_summaries",
                    edition.GetProperty("content_rights").GetString());
                Assert.Contains(edition.GetProperty("support_gaps").EnumerateArray(), gap =>
                    gap.GetProperty("category").GetString() == "privacy" &&
                    gap.GetProperty("code").GetString() == "privacy_lifecycle_unsupported");
                Assert.Equal(editionId, exactEdition.GetProperty("edition_id").GetString());
                Assert.Equal(61, entries.Count(static entry =>
                    entry.GetProperty("kind").GetString() == "criterion"));
                Assert.All(entries, entry => Assert.False(entry.TryGetProperty("text", out _)));
                Assert.Equal(3, availability.GetProperty("items").GetArrayLength());
                Assert.Equal("bdgrz:focus:cc6-1:asset-inventory",
                    Assert.Single(focus.GetProperty("items").EnumerateArray())
                        .GetProperty("identifier").GetString());
                Assert.Equal("CC6.1", criterion.GetProperty("source_identifier").GetString());
                Assert.Equal(HttpStatusCode.NotFound, missingEntry.StatusCode);
                Assert.Equal(HttpStatusCode.BadRequest, invalidFilter.StatusCode);
                Assert.Equal(HttpStatusCode.NotFound, missingEdition.StatusCode);
                Assert.Equal(editionId, Assert.Single(Result(mcpEditions).EnumerateArray())
                    .GetProperty("edition_id").GetString());
                Assert.Equal(18, Result(mcpEntries).GetProperty("items").GetArrayLength());
                Assert.Equal("processing_integrity",
                    Result(mcpEntry).GetProperty("category").GetString());

                // Act: select concurrently with a plan revision at the same expected revision.
                var plan = Plan();
                var selectTask = owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/criteria-edition/selections/{Uuid.CreateVersion4()}", new { program_id = programId, expected_revision = 1, edition_id = editionId }, cancellationToken: TestContext.Current.CancellationToken);
                var reviseTask = owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/revisions/{Uuid.CreateVersion4()}", new { program_id = programId, expected_revision = 1, name = "Criteria program revised", plan }, cancellationToken: TestContext.Current.CancellationToken);
                using var raceSelect = await selectTask;
                using var raceRevise = await reviseTask;

                // Assert: exactly one writer wins; the loser gets a version conflict.
                Assert.Equal(
                    new[] { HttpStatusCode.OK, HttpStatusCode.Conflict },
                    new[] { raceSelect.StatusCode, raceRevise.StatusCode }.Order());
                var selectionExpectedRevision = 1L;
                if (raceSelect.StatusCode == HttpStatusCode.Conflict)
                {
                    using var afterRevise = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/criteria-edition/selections/{Uuid.CreateVersion4()}", new { program_id = programId, expected_revision = 2, edition_id = editionId }, cancellationToken: TestContext.Current.CancellationToken);
                    Assert.Equal(HttpStatusCode.OK, afterRevise.StatusCode);
                    selectionExpectedRevision = 2;
                }

                // Act: retry the selection (HTTP and MCP) and probe invalid selections.
                using var httpRetry = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/criteria-edition/selections/{Uuid.CreateVersion4()}", new { program_id = programId, expected_revision = selectionExpectedRevision, edition_id = editionId }, cancellationToken: TestContext.Current.CancellationToken);
                _ = await mcp.When("bdgrz.program.criteria.select",
                    new Dictionary<string, object?>
                    {
                        ["command_id"] = Uuid.CreateVersion4().ToString(),
                        ["tenant_id"] = tenantId,
                        ["program_id"] = programId,
                        ["expected_revision"] = selectionExpectedRevision,
                        ["edition_id"] = editionId,
                    }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
                if (raceSelect.StatusCode == HttpStatusCode.OK)
                {
                    using var afterSelect = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/revisions/{Uuid.CreateVersion4()}", new { program_id = programId, expected_revision = 2, name = "Criteria program revised", plan }, cancellationToken: TestContext.Current.CancellationToken);
                    Assert.Equal(HttpStatusCode.OK, afterSelect.StatusCode);
                }
                using var unknownEdition = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/criteria-edition/selections/{Uuid.CreateVersion4()}", new { program_id = programId, expected_revision = 3, edition_id = Uuid.CreateVersion4() }, cancellationToken: TestContext.Current.CancellationToken);
                using var missingProgram = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/criteria-edition/selections/{Uuid.CreateVersion4()}", new { program_id = Uuid.CreateVersion4(), expected_revision = 1, edition_id = editionId }, cancellationToken: TestContext.Current.CancellationToken);
                await WaitForProgramAsync(owner.ForTenant(tenantId), $"/v1/programs/{programId}", 3);
                var projected = await ReadJsonAsync(await owner.ForTenant(tenantId).GetAsync(
                    $"/v1/programs/{programId}?minimum_revision=3", Xunit.TestContext.Current.CancellationToken));
                var history = await ReadJsonAsync(await owner.ForTenant(tenantId).GetAsync(
                    $"/v1/revisions?program_id={programId}&minimum_program_revision=3&limit=10", Xunit.TestContext.Current.CancellationToken));
                var mcpProgram = await mcp.When("bdgrz.program.get",
                    new Dictionary<string, object?>
                    {
                        ["tenant_id"] = tenantId,
                        ["program_id"] = programId,
                        ["minimum_revision"] = 3,
                    }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
                var selections = new List<ProgramCriteriaEditionSelected>();
                var store = (worker?.Services ?? factory.Services)
                    .GetRequiredService<IEventStore>();
                await foreach (var record in store.ReadAsync(new ComplianceProgram(
                                       Uuid.Parse(tenantId, CultureInfo.InvariantCulture),
                                       Uuid.Parse(programId, CultureInfo.InvariantCulture)).Stream,
                                   0, CancellationToken.None))
                    if (record.Event is ProgramCriteriaEditionSelected { ChangeCount: 1 } selection)
                        selections.Add(selection);

                // Assert: retries are idempotent and the projection preserves the exact edition.
                Assert.Equal(HttpStatusCode.OK, httpRetry.StatusCode);
                Assert.Equal(HttpStatusCode.BadRequest, unknownEdition.StatusCode);
                Assert.Equal(HttpStatusCode.NotFound, missingProgram.StatusCode);
                var stored = Assert.Single(selections);
                Assert.Equal(editionId, stored.EditionId.ToString());
                Assert.Equal("member", stored.Operation.Actor.Kind);
                Assert.Equal(3, projected.GetProperty("revision").GetInt64());
                Assert.Equal(editionId, projected.GetProperty("criteria_edition_id").GetString());
                Assert.Equal(editionId, Result(mcpProgram).GetProperty("criteria_edition_id")
                    .GetString());
                var revisions = history.GetProperty("items").EnumerateArray()
                    .ToDictionary(static item => item.GetProperty("revision").GetInt64());
                Assert.Equal(JsonValueKind.Null,
                    revisions[1].GetProperty("criteria_edition_id").ValueKind);
                Assert.Equal(editionId, revisions[3].GetProperty("criteria_edition_id").GetString());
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

    static JsonElement Result(McpCallSnapshot result) =>
        Assert.IsType<JsonElement>(result.StructuredJson).GetProperty("result");

    static async Task<string> CreateProgramAsync(HttpClient owner, string tenantId)
    {
        await TeamAuthorityE2ESupport.WaitForFounderAdministrationAsync(owner, tenantId);
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/programs/{Uuid.CreateVersion4()}",
                new { name = "Criteria program", plan = Plan() });
            if (response.StatusCode == HttpStatusCode.OK)
                return (await ReadJsonAsync(response)).GetProperty("program_id").GetString()!;
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                await response.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }
        throw new TimeoutException("Program creation remained unauthorized after tenant bootstrap.");
    }

    static async Task WaitForProgramAsync(TenantHttpClient client, string path, long revision)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync($"{path}{(path.Contains('?') ? '&' : '?')}minimum_revision={revision}");
            if (response.StatusCode == HttpStatusCode.OK)
                return;
            await Task.Delay(250);
        }
        throw new TimeoutException($"The program projection did not reach revision {revision}.");
    }

    static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        using (response)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return document.RootElement.Clone();
        }
    }

    static object Plan() => new
    {
        target_readiness_date = "2027-01-31",
        target_type_i_as_of_date = "2027-03-31",
        target_type_ii_start_date = "2027-04-01",
        target_type_ii_end_date = "2028-03-31",
        readiness_advisor = "Criteria advisor",
        audit_firm = (string?)null,
    };
}
