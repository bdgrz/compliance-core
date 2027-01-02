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
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.SourceUse.Handlers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Authorizers;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class PersonE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    [Fact]
    public async Task ShouldRecordReviseAndIsolatePeopleGivenStandaloneHost()
    {
        // Arrange
        await using var factory = E2EAppFactory.Create(broker);
        using var owner = factory.CreateClient();
        using var outsider = factory.CreateClient();
        await TenantInvitationTestSupport.LoginAsync(owner,
            $"person-owner-{Guid.NewGuid():N}@example.com");
        await TenantInvitationTestSupport.LoginAsync(outsider,
            $"person-outsider-{Guid.NewGuid():N}@example.com");
        var tenantId = await CreateTenantAsync(owner);
        var otherTenantId = await CreateTenantAsync(owner);

        // Act
        var personId = await RecordWhenAuthorizedAsync(owner.ForTenant(tenantId), "/v1/people", new
        {
            display_name = "Ada Lovelace",
            work_email = "ada@example.com",
            personal_contact = new
            {
                personal_email = "ada.personal@example.com",
                personal_phone = "+1 202 555 0147",
            },
        });
        var original = await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/people/{personId}", 1);
        using var revised = await owner.ForTenant(tenantId).PostAsJsonAsync($"/v1/people/{personId}/detail-changes/{Guid.NewGuid():D}", new
        {
            expected_revision = 1,
            display_name = "Ada King",
            work_email = "ada@example.com",
        }, cancellationToken: TestContext.Current.CancellationToken);
        using var stale = await owner.ForTenant(tenantId).PostAsJsonAsync($"/v1/people/{personId}/detail-changes/{Guid.NewGuid():D}", new
        {
            expected_revision = 1,
            display_name = "Stale",
        }, cancellationToken: TestContext.Current.CancellationToken);
        using var invalid = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/people/{Guid.NewGuid():D}", new
        {
            display_name = "Nobody",
            work_email = "not-an-email",
        }, cancellationToken: TestContext.Current.CancellationToken);
        var current = await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/people/{personId}", 2);
        using var listed = await owner.ForTenant(tenantId).GetAsync("/v1/people?limit=1", Xunit.TestContext.Current.CancellationToken);
        using var invalidLimit = await owner.ForTenant(tenantId).GetAsync("/v1/people?limit=201", Xunit.TestContext.Current.CancellationToken);
        using var invalidCursor = await owner.ForTenant(tenantId).GetAsync("/v1/people?cursor=invalid", Xunit.TestContext.Current.CancellationToken);
        using var outsiderRead = await outsider.ForTenant(tenantId).GetAsync($"/v1/people/{personId}", Xunit.TestContext.Current.CancellationToken);
        using var outsiderList = await outsider.ForTenant(tenantId).GetAsync("/v1/people", Xunit.TestContext.Current.CancellationToken);
        using var outsiderWrite = await outsider.ForTenant(tenantId).PutAsJsonAsync($"/v1/people/{Guid.NewGuid():D}",
            new { display_name = "Intruder" }, Xunit.TestContext.Current.CancellationToken);
        using var otherTenantRead = await owner.ForTenant(otherTenantId).GetAsync($"/v1/people/{personId}", Xunit.TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("Ada Lovelace", original.GetProperty("display_name").GetString());
        Assert.Equal("ada.personal@example.com", original.GetProperty("personal_contact")
            .GetProperty("personal_email").GetString());
        Assert.Equal("manual", original.GetProperty("source_kind").GetString());
        Assert.Equal("member", original.GetProperty("last_changed_by")
            .GetProperty("kind").GetString());
        Assert.Equal(HttpStatusCode.OK, revised.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal("Ada King", current.GetProperty("display_name").GetString());
        Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
        var listedPage = await ReadAsync(listed);
        Assert.Equal(personId, listedPage.GetProperty("items")[0]
            .GetProperty("person_id").GetString());
        var listedPerson = listedPage.GetProperty("items")[0];
        Assert.Equal(JsonValueKind.Null, listedPerson.GetProperty("personal_contact").ValueKind);
        Assert.True(listedPerson.GetProperty("restricted_fields_redacted").GetBoolean());
        Assert.Equal(HttpStatusCode.BadRequest, invalidLimit.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidCursor.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, outsiderRead.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, outsiderList.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, outsiderWrite.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherTenantRead.StatusCode);
        await using (var mcp = await McpScenario.ConnectAsync(owner,
                         new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
        {
            _ = await mcp.When("bdgrz.workforce.person.record", new Dictionary<string, object?>
            {
                ["person_id"] = Guid.NewGuid(),
                ["tenant_id"] = tenantId,
                ["display_name"] = "Grace Hopper",
            }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            _ = await mcp.When("bdgrz.workforce.person.get", new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId,
                ["person_id"] = personId,
            }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            _ = await mcp.When("bdgrz.workforce.person.revise", new Dictionary<string, object?>
            {
                ["command_id"] = Guid.NewGuid(),
                ["tenant_id"] = tenantId,
                ["person_id"] = personId,
                ["expected_revision"] = 2,
                ["display_name"] = "Augusta Ada King",
            }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
        }
        var third = await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/people/{personId}", 3);
        Assert.Equal("Augusta Ada King", third.GetProperty("display_name").GetString());
        Assert.Equal(JsonValueKind.Null, third.GetProperty("work_email").ValueKind);
        await using (var mcp = await McpScenario.ConnectAsync(outsider,
                         new Uri(outsider.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
        {
            _ = await mcp.When("bdgrz.workforce.person.get", new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId,
                ["person_id"] = personId,
            }, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
            _ = await mcp.When("bdgrz.workforce.person.list", new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId,
            }, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
        }
    }

    [Fact]
    public async Task ShouldReturnTransientLagAndRecoverGivenSplitWorkerRestart()
    {
        // Arrange
        var applicationName = $"compliance-person-split-{Guid.NewGuid():N}";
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
            $"person-split-owner-{Guid.NewGuid():N}@example.com");
        var tenantId = await CreateTenantAsync(owner);
        var firstId = await RecordWhenAuthorizedAsync(owner.ForTenant(tenantId), "/v1/people",
            new
            {
                display_name = "Ada Lovelace",
                personal_contact = new { personal_email = "ada.personal@example.com" },
            });
        var first = await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/people/{firstId}", 1);
        Assert.Equal("ada.personal@example.com", first.GetProperty("personal_contact")
            .GetProperty("personal_email").GetString());
        await worker.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);

        // Act
        using var created = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/people/{Guid.NewGuid():D}",
            new { display_name = "Grace Hopper" }, Xunit.TestContext.Current.CancellationToken);
        var personId = (await ReadAsync(created)).GetProperty("person_id").GetString();
        using var laggedGet = await owner.ForTenant(tenantId).GetAsync($"/v1/people/{personId}", Xunit.TestContext.Current.CancellationToken);
        using var laggedList = await owner.ForTenant(tenantId).GetAsync("/v1/people", Xunit.TestContext.Current.CancellationToken);
        using var restarted = BuildWorker(applicationName);
        await restarted.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        try
        {
            var projected = await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/people/{personId}", 1);
            using var listed = await owner.ForTenant(tenantId).GetAsync("/v1/people", Xunit.TestContext.Current.CancellationToken);

            // Assert
            Assert.Equal(HttpStatusCode.OK, created.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, laggedGet.StatusCode);
            Assert.Equal("true", laggedGet.Headers.GetValues("Portia-Transient").Single());
            Assert.Equal(HttpStatusCode.Conflict, laggedList.StatusCode);
            Assert.Equal("true", laggedList.Headers.GetValues("Portia-Transient").Single());
            Assert.Equal("Grace Hopper", projected.GetProperty("display_name").GetString());
            Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
            Assert.Equal(2, (await ReadAsync(listed)).GetProperty("items").GetArrayLength());
        }
        finally
        {
            await restarted.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        }
    }

    static async Task<Guid> CreateTenantAsync(HttpClient owner)
    {
        using var tenant = await owner.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
        {
            name = "Workforce tenant",
            slug = $"people-{Guid.NewGuid():N}"[..24],
        });
        Assert.Equal(HttpStatusCode.Created, tenant.StatusCode);
        return Guid.Parse((await ReadAsync(tenant)).GetProperty("tenant_id").GetString()!);
    }

    /// <summary>Retries until the tenant bootstrap and workforce grant backfill have landed.</summary>
    static async Task<string> RecordWhenAuthorizedAsync(TenantHttpClient owner, string path,
        object body)
    {
        var personId = Guid.NewGuid();
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.PutAsJsonAsync($"{path}/{personId:D}", body);
            if (response.StatusCode == HttpStatusCode.OK)
                return (await ReadAsync(response)).GetProperty("person_id").GetString()!;
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                await response.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }
        throw new TimeoutException("Recording a person never became authorized after tenant bootstrap.");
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
        throw new TimeoutException("The person projection did not catch up.");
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
