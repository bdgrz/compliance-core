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
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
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
using Badger.Features.UserIdentities.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.Programs.Aggregates;
using Badger.Features.Programs.Events;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class ClientServiceActorE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldKeepActionActorGivenChangedDisplayInStandaloneAndSplitHosts(bool splitHosts)
    {
        // Arrange
        var applicationName = $"compliance-service-actor-{Guid.NewGuid():N}";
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
                var originalEmail = $"service-original-{Guid.NewGuid():N}@example.com";
                var revisedEmail = $"service-revised-{Guid.NewGuid():N}@example.com";
                var retiredEmail = $"service-retired-{Guid.NewGuid():N}@example.com";
                var userId = await TenantInvitationTestSupport.LoginAsync(owner, originalEmail);
                using var tenantResponse = await owner.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
                {
                    name = "Service actor tenant",
                    slug = $"service-actor-{Guid.NewGuid():N}"[..24],
                }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.Created, tenantResponse.StatusCode);
                var tenantId = (await ReadJsonAsync(tenantResponse)).GetProperty("tenant_id")
                    .GetString()!;
                var memberId = RbacIds.Member(
                    Uuid.Parse(tenantId, CultureInfo.InvariantCulture),
                    Uuid.Parse(userId, CultureInfo.InvariantCulture)).ToString();
                var programId = await CreateProgramAsync(owner, tenantId);
                var serviceId = await CreateServiceAsync(owner, tenantId, programId);
                var createdView = await WaitForCurrentAsync(owner.ForTenant(tenantId), $"/v1/client-services/{serviceId}", 1);
                AssertActor(createdView.GetProperty("last_changed_by"), memberId, originalEmail);

                // Act: a second developer identity changes the cookie display, while the
                // platform user and tenant member remain the same.
                Assert.Equal(userId, await TenantInvitationTestSupport.LoginAsync(owner, revisedEmail));
                using var revised = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/client-services/{serviceId}/revisions/{Uuid.CreateVersion4()}", new
                {
                    expected_revision = 1,
                    name = "Payroll",
                    purpose = "Monthly payroll",
                    owner_reference = "Finance",
                }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, revised.StatusCode);
                var revisedView = await WaitForCurrentAsync(owner.ForTenant(tenantId), $"/v1/client-services/{serviceId}", 2);
                AssertActor(revisedView.GetProperty("last_changed_by"), memberId, revisedEmail);
                Assert.Equal(userId, await TenantInvitationTestSupport.LoginAsync(owner, retiredEmail));
                using var retired = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/client-services/{serviceId}/retirements/{Uuid.CreateVersion4()}", new { expected_revision = 2, rationale = "Service ended" }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, retired.StatusCode);

                // Assert: the latest actor changes, but each immutable revision keeps the
                // display captured when its event was written.
                var current = await WaitForCurrentAsync(owner.ForTenant(tenantId), $"/v1/client-services/{serviceId}", 3);
                var revisions = await WaitForHistoryAsync(owner.ForTenant(tenantId), $"/v1/client-services/{serviceId}", 3);
                Assert.Equal("retired", current.GetProperty("status").GetString());
                AssertActor(current.GetProperty("last_changed_by"), memberId, retiredEmail);
                using var currentListResponse = await owner.ForTenant(tenantId).GetAsync("/v1/client-services", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, currentListResponse.StatusCode);
                var currentList = (await ReadJsonAsync(currentListResponse)).GetProperty("items");
                AssertActor(Assert.Single(currentList.EnumerateArray(),
                        item => item.GetProperty("service_id").GetString() == serviceId)
                    .GetProperty("last_changed_by"), memberId, retiredEmail);
                Assert.Equal([1L, 2L, 3L], revisions.Select(item => item.GetProperty("revision")
                    .GetInt64()));
                AssertActor(revisions[0].GetProperty("actor"), memberId, originalEmail);
                AssertActor(revisions[1].GetProperty("actor"), memberId, revisedEmail);
                AssertActor(revisions[2].GetProperty("actor"), memberId, retiredEmail);
                for (var revision = 1; revision <= 3; revision++)
                {
                    using var exactResponse = await owner.ForTenant(tenantId).GetAsync($"/v1/client-service-revision?service_id={serviceId}&revision={revision}", Xunit.TestContext.Current.CancellationToken);
                    Assert.Equal(HttpStatusCode.OK, exactResponse.StatusCode);
                    var exact = await ReadJsonAsync(exactResponse);
                    AssertActor(exact.GetProperty("actor"), memberId,
                        new[] { originalEmail, revisedEmail, retiredEmail }[revision - 1]);
                }

                var stored = new List<DomainEvent>();
                await foreach (var record in factory.Services.GetRequiredService<IEventStore>()
                                   .ReadAsync(new EventStreamAddress(tenantId, "client-services",
                                           serviceId), 0, CancellationToken.None))
                    stored.Add(record.Event);
                Assert.Collection(stored,
                    ev => Assert.Equal(ActorReference.ForMember(
                        Uuid.Parse(memberId, CultureInfo.InvariantCulture), originalEmail),
                        Assert.IsType<ClientServiceCreated>(ev).Operation.Actor),
                    ev => Assert.Equal(ActorReference.ForMember(
                        Uuid.Parse(memberId, CultureInfo.InvariantCulture), revisedEmail),
                        Assert.IsType<ClientServiceRevised>(ev).Operation.Actor),
                    ev => Assert.Equal(ActorReference.ForMember(
                        Uuid.Parse(memberId, CultureInfo.InvariantCulture), retiredEmail),
                        Assert.IsType<ClientServiceRetired>(ev).Operation.Actor));

                await using var mcp = await McpScenario.ConnectAsync(owner,
                    new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);
                var input = new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantId,
                    ["service_id"] = serviceId,
                };
                var mcpCurrent = Assert.IsType<JsonElement>((await mcp.When(
                    "bdgrz.client-service.get", input, Xunit.TestContext.Current.CancellationToken).ExpectSuccess()).StructuredJson)
                    .GetProperty("result");
                AssertActor(mcpCurrent.GetProperty("last_changed_by"), memberId, retiredEmail);
                var mcpCurrentList = Assert.IsType<JsonElement>((await mcp.When(
                    "bdgrz.client-service.list", new Dictionary<string, object?>
                    {
                        ["tenant_id"] = tenantId,
                    }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess()).StructuredJson).GetProperty("result").GetProperty("items");
                AssertActor(Assert.Single(mcpCurrentList.EnumerateArray(),
                        item => item.GetProperty("service_id").GetString() == serviceId)
                    .GetProperty("last_changed_by"), memberId, retiredEmail);
                var mcpHistory = Assert.IsType<JsonElement>((await mcp.When(
                    "bdgrz.client-service.revisions.list", input, Xunit.TestContext.Current.CancellationToken).ExpectSuccess()).StructuredJson)
                    .GetProperty("result").GetProperty("items");
                Assert.Equal(3, mcpHistory.GetArrayLength());
                AssertActor(mcpHistory[0].GetProperty("actor"), memberId, originalEmail);
                AssertActor(mcpHistory[1].GetProperty("actor"), memberId, revisedEmail);
                AssertActor(mcpHistory[2].GetProperty("actor"), memberId, retiredEmail);
                var mcpExactInput = new Dictionary<string, object?>(input) { ["revision"] = 1 };
                var mcpExact = Assert.IsType<JsonElement>((await mcp.When(
                    "bdgrz.client-service.revision.get", mcpExactInput, Xunit.TestContext.Current.CancellationToken).ExpectSuccess())
                    .StructuredJson).GetProperty("result");
                AssertActor(mcpExact.GetProperty("actor"), memberId, originalEmail);

                // Rehydrate from persisted events after all three actions. No member
                // directory lookup participates in replay or the history projection.
                await using var scope = factory.Services.CreateAsyncScope();
                var aggregate = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
                    .HydrateAsync(new ClientService(
                        Uuid.Parse(tenantId, CultureInfo.InvariantCulture),
                        Uuid.Parse(serviceId, CultureInfo.InvariantCulture)), TestContext.Current.CancellationToken);
                Assert.Equal(3, aggregate.Revision);
                Assert.False(aggregate.IsActive);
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

    static async Task<string> CreateProgramAsync(HttpClient owner, string tenantId)
    {
        await TeamAuthorityE2ESupport.WaitForFounderAdministrationAsync(owner, tenantId);
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/programs/{Uuid.CreateVersion4()}", new
            {
                name = "Service actor program",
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
                return (await ReadJsonAsync(response)).GetProperty("program_id").GetString()!;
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

    static async Task<JsonElement> WaitForCurrentAsync(TenantHttpClient owner, string path,
        long revision)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.GetAsync(path);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                var current = await ReadJsonAsync(response);
                if (current.GetProperty("revision").GetInt64() == revision)
                    return current;
            }
            await Task.Delay(250);
        }
        throw new TimeoutException($"Service revision {revision} did not project.");
    }

    static async Task<JsonElement[]> WaitForHistoryAsync(TenantHttpClient owner, string path,
        int count)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.GetAsync($"{path}/revisions");
            if (response.StatusCode == HttpStatusCode.OK)
            {
                var items = (await ReadJsonAsync(response)).GetProperty("items")
                    .EnumerateArray().ToArray();
                if (items.Length == count)
                    return items;
            }
            await Task.Delay(250);
        }
        throw new TimeoutException($"Service history did not reach {count} revisions.");
    }

    static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    static void AssertActor(JsonElement actor, string memberId, string display)
    {
        Assert.Equal("member", actor.GetProperty("kind").GetString());
        Assert.Equal(memberId, actor.GetProperty("id").GetString());
        Assert.Equal(display, actor.GetProperty("display").GetString());
    }
}
