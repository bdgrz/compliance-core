using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Badger;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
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
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.Providers.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class WorkforceServiceIdentityE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    [Fact]
    public async Task ShouldKeepRecordedExpiryAndGovernProvenanceAndAccountCorrelationGivenStandaloneHost()
    {
        // Arrange
        await using var factory = E2EAppFactory.Create(broker);
        using var owner = factory.CreateClient();
        using var other = factory.CreateClient();
        var ownerUserId = await TenantInvitationTestSupport.LoginAsync(owner, $"nhi-owner-{Guid.NewGuid():N}@example.com");
        await TenantInvitationTestSupport.LoginAsync(other, $"nhi-other-{Guid.NewGuid():N}@example.com");
        var tenantId = await CreateTenantAsync(owner, "NHI tenant");
        await JoinPowerUsersTeamAsync(factory.Services, owner, tenantId, ownerUserId);
        var otherTenantId = await CreateTenantAsync(other, "Other NHI tenant");
        var personId = await PutWhenAuthorizedAsync(owner.ForTenant(tenantId), $"/v1/people/{Guid.NewGuid()}",
            new { display_name = "Ada Lovelace" }, "person_id");
        var identityId = await PostWhenAuthorizedAsync(owner.ForTenant(tenantId), "/v1/service-identities",
            Terms(personId, Today.AddDays(60)), "service_identity_id");
        var identityPath = $"/v1/service-identities/{identityId}";
        var recorded = await WaitAsync(owner.ForTenant(tenantId), $"{identityPath}?minimum_revision=1", static _ => true);

        // Act
        using var past = await owner.ForTenant(tenantId).PostAsJsonAsync("/v1/service-identities",
            Terms(personId, Today.AddDays(-1)), Xunit.TestContext.Current.CancellationToken);
        using var source = await owner.ForTenant(tenantId).PostAsJsonAsync("/v1/workforce-source-observations", new
        {
            source = new { source_kind = "provider", source_system = "github", source_record_id = "bot-100", source_revision = "v1" },
            target_kind = "service_identity",
            target_id = identityId,
            expected_target_revision = 1,
            observed_at = DateTimeOffset.UtcNow.AddDays(-1),
            facts = new
            {
                service_identity = new
                {
                    display_name = "Deploy bot",
                    identity_kind = "bot",
                    environment = "production",
                    lifecycle_status = "active",
                    expires_on = Today.AddDays(60),
                },
            },
        }, cancellationToken: TestContext.Current.CancellationToken);
        var observationId = (await ReadAsync(source)).GetProperty("observation_id").GetString();
        var sourcePath = $"/v1/workforce-source-observations/{observationId}";
        _ = await WaitAsync(owner.ForTenant(tenantId), $"{sourcePath}?minimum_revision=1", static _ => true);
        using var previewResponse = await owner.ForTenant(tenantId).GetAsync($"{sourcePath}/preview", Xunit.TestContext.Current.CancellationToken);
        var preview = await ReadAsync(previewResponse);
        using var accepted = await owner.ForTenant(tenantId).PutAsJsonAsync($"{sourcePath}/decision", new
        {
            expected_revision = 1,
            expected_target_revision = 1,
            outcome = "accepted",
            note = "Provider facts checked",
        }, cancellationToken: TestContext.Current.CancellationToken);
        var reconciled = await WaitAsync(owner.ForTenant(tenantId), $"{sourcePath}?minimum_revision=2", static _ => true);
        using var blankPurpose = await owner.ForTenant(tenantId).PutAsJsonAsync($"{identityPath}/purpose", Purpose(1, " "), Xunit.TestContext.Current.CancellationToken);
        using var revised = await owner.ForTenant(tenantId).PutAsJsonAsync($"{identityPath}/purpose", Purpose(1, "Approved release purpose"), Xunit.TestContext.Current.CancellationToken);
        var repurposed = await WaitAsync(owner.ForTenant(tenantId), $"{identityPath}?minimum_revision=2", static _ => true);
        var populationId = await OpenAcceptedPopulationAsync(owner.ForTenant(tenantId));
        using var classified = await owner.ForTenant(tenantId).PutAsJsonAsync(
            $"/v1/access-populations/{populationId}/classifications/{Guid.NewGuid()}", Classification(identityId), Xunit.TestContext.Current.CancellationToken);
        var principals = await WaitAsync(owner.ForTenant(tenantId), $"/v1/access-populations/{populationId}/principals",
            static body => body.GetProperty("items").EnumerateArray().Any(item => item.GetProperty("classification").GetString() == "nhi"));
        using var unknownIdentity = await owner.ForTenant(tenantId).PutAsJsonAsync(
            $"/v1/access-populations/{populationId}/classifications/{Guid.NewGuid()}", Classification(Guid.NewGuid().ToString()), Xunit.TestContext.Current.CancellationToken);
        using var otherGet = await other.ForTenant(tenantId).GetAsync(identityPath, Xunit.TestContext.Current.CancellationToken);
        using var otherList = await other.ForTenant(tenantId).GetAsync("/v1/service-identities", Xunit.TestContext.Current.CancellationToken);
        using var otherSource = await other.ForTenant(tenantId).GetAsync(sourcePath, Xunit.TestContext.Current.CancellationToken);
        using var otherPrincipals = await other.ForTenant(tenantId).GetAsync($"/v1/access-populations/{populationId}/principals", Xunit.TestContext.Current.CancellationToken);
        using var otherCrossPath = await other.ForTenant(otherTenantId).GetAsync($"/v1/service-identities/{identityId}", Xunit.TestContext.Current.CancellationToken);
        using var otherCrossSource = await other.ForTenant(otherTenantId).GetAsync($"/v1/workforce-source-observations/{observationId}", Xunit.TestContext.Current.CancellationToken);
        var otherOwn = await WaitAsync(other.ForTenant(otherTenantId), "/v1/service-identities", static _ => true);
        await using var mcp = await McpScenario.ConnectAsync(owner, new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);
        _ = await mcp.When("bdgrz.workforce.source.preview", new Dictionary<string, object?>
        {
            ["tenant_id"] = tenantId,
            ["observation_id"] = observationId,
        }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();

        // Assert
        Assert.False(recorded.GetProperty("expired").GetBoolean());
        Assert.Equal(Today.AddDays(60).ToString("O", CultureInfo.InvariantCulture), recorded.GetProperty("expires_on").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, past.StatusCode);
        Assert.Equal("corroborating", preview.GetProperty("source_authority").GetString());
        Assert.True(preview.GetProperty("can_accept").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.True(reconciled.GetProperty("accepted_for_current_revision").GetBoolean());
        Assert.Equal("provider", reconciled.GetProperty("source").GetProperty("source_kind").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, blankPurpose.StatusCode);
        Assert.Equal(HttpStatusCode.OK, revised.StatusCode);
        Assert.Equal(Today.AddDays(60).ToString("O", CultureInfo.InvariantCulture), repurposed.GetProperty("expires_on").GetString());
        Assert.False(repurposed.GetProperty("expired").GetBoolean());
        Assert.Equal(personId, repurposed.GetProperty("owner_id").GetString());
        Assert.Equal("Approved release purpose", repurposed.GetProperty("purpose").GetString());
        Assert.Equal(HttpStatusCode.OK, classified.StatusCode);
        var correlated = principals.GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("provider_subject_id").GetString() == "deploy-bot");
        Assert.Equal(identityId, correlated.GetProperty("current").GetProperty("service_identity_id").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, unknownIdentity.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherGet.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherList.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherSource.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherPrincipals.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherCrossPath.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherCrossSource.StatusCode);
        Assert.Empty(otherOwn.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task ShouldRecoverNhiRevisionAndCorrelationGivenSplitWorkerRestart()
    {
        // Arrange
        var applicationName = $"compliance-nhi-split-{Guid.NewGuid():N}";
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
        var ownerUserId = await TenantInvitationTestSupport.LoginAsync(owner, $"nhi-split-{Guid.NewGuid():N}@example.com");
        var tenantId = await CreateTenantAsync(owner, "NHI split tenant");
        await JoinPowerUsersTeamAsync(factory.Services, owner, tenantId, ownerUserId);
        var personId = await PutWhenAuthorizedAsync(owner.ForTenant(tenantId), $"/v1/people/{Guid.NewGuid()}",
            new { display_name = "Ada Lovelace" }, "person_id");
        var identityId = await PostWhenAuthorizedAsync(owner.ForTenant(tenantId), "/v1/service-identities",
            Terms(personId, Today.AddDays(30)), "service_identity_id");
        var identityPath = $"/v1/service-identities/{identityId}";
        _ = await WaitAsync(owner.ForTenant(tenantId), $"{identityPath}?minimum_revision=1", static _ => true);
        var populationId = await OpenAcceptedPopulationAsync(owner.ForTenant(tenantId));
        await worker.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);

        // Act
        using var revised = await owner.ForTenant(tenantId).PutAsJsonAsync($"{identityPath}/purpose", Purpose(1, "Approved release purpose"), Xunit.TestContext.Current.CancellationToken);
        using var lagged = await owner.ForTenant(tenantId).GetAsync($"{identityPath}?minimum_revision=2", Xunit.TestContext.Current.CancellationToken);
        using var classified = await owner.ForTenant(tenantId).PutAsJsonAsync(
            $"/v1/access-populations/{populationId}/classifications/{Guid.NewGuid()}", Classification(identityId), Xunit.TestContext.Current.CancellationToken);
        using var restarted = BuildWorker(applicationName);
        await restarted.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        try
        {
            var repurposed = await WaitAsync(owner.ForTenant(tenantId), $"{identityPath}?minimum_revision=2", static _ => true);
            var principals = await WaitAsync(owner.ForTenant(tenantId), $"/v1/access-populations/{populationId}/principals",
                static body => body.GetProperty("items").EnumerateArray().Any(item => item.GetProperty("classification").GetString() == "nhi"));

            // Assert
            Assert.Equal(HttpStatusCode.OK, revised.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, lagged.StatusCode);
            Assert.Equal("true", lagged.Headers.GetValues("Portia-Transient").Single());
            Assert.Equal(HttpStatusCode.OK, classified.StatusCode);
            Assert.Equal("Approved release purpose", repurposed.GetProperty("purpose").GetString());
            Assert.Equal(Today.AddDays(30).ToString("O", CultureInfo.InvariantCulture), repurposed.GetProperty("expires_on").GetString());
            Assert.Equal(identityId, principals.GetProperty("items").EnumerateArray()
                .Single(item => item.GetProperty("provider_subject_id").GetString() == "deploy-bot")
                .GetProperty("current").GetProperty("service_identity_id").GetString());
        }
        finally
        {
            await restarted.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        }
    }

    static object Terms(string personId, DateOnly expiresOn) => new
    {
        display_name = "Deploy bot",
        identity_kind = "bot",
        purpose = "Approved deploy purpose",
        owner_kind = "person",
        owner_id = personId,
        review_by = Today.AddDays(90),
        environment = "production",
        expires_on = expiresOn,
    };

    static object Purpose(long revision, string purpose) => new { expected_revision = revision, purpose };

    static object Classification(string identityId) => new
    {
        provider_subject_id = "deploy-bot",
        expected_revision = 0,
        classification = "nhi",
        rationale = "Deploy automation governed as a service identity.",
        service_identity_id = identityId,
    };

    static async Task<string> OpenAcceptedPopulationAsync(TenantHttpClient owner)
    {
        var systemOwnerId = await PutWhenAuthorizedAsync(owner, $"/v1/people/{Guid.NewGuid()}",
            new { display_name = "Inventory System Owner" }, "person_id");
        var accessOwnerId = await PutWhenAuthorizedAsync(owner, $"/v1/people/{Guid.NewGuid()}",
            new { display_name = "Inventory Access Owner" }, "person_id");
        var applicationId = await PutWhenAuthorizedAsync(owner, $"/v1/applications/{Guid.NewGuid()}",
            new
            {
                name = "GitHub",
                purpose = "Source hosting",
                classification = "internal",
                system_owner_person_id = systemOwnerId,
                access_owner_person_id = accessOwnerId,
                application_kind = "saas",
                criticality = "high",
            }, "application_id");
        using var declared = await owner.PutAsJsonAsync($"/v1/system-instances/{Guid.NewGuid()}",
            new { application_id = applicationId, expected_application_revision = 1, name = "Organization", kind = "aws_account" });
        Assert.Equal(HttpStatusCode.OK, declared.StatusCode);
        var instanceId = (await ReadAsync(declared)).GetProperty("system_instance_id").GetString();
        var populationId = await PutWhenAuthorizedAsync(owner, $"/v1/access-populations/{Guid.NewGuid()}", new
        {
            application_id = applicationId,
            system_instance_id = instanceId,
            expected_system_instance_revision = 1,
            observed_at = DateTimeOffset.UtcNow.AddMinutes(-5),
            source = "Organization export reviewed by the access owner",
        }, "population_id");
        using var facts = await owner.PutAsJsonAsync($"/v1/access-population-facts/{Guid.NewGuid()}", new
        {
            population_id = populationId,
            expected_revision = 1,
            principals = new[]
            {
                new { provider_subject_id = "deploy-bot", principal_kind = "app_installation", display_name = "Deploy bot", status = "active" },
            },
            entitlements = new[]
            {
                new { provider_entitlement_id = "write", entitlement_kind = "permission", display_name = "Write" },
            },
            group_members = Array.Empty<object>(),
            assignments = new[] { new { principal_provider_subject_id = "deploy-bot", provider_entitlement_id = "write" } },
        });
        Assert.Equal(HttpStatusCode.OK, facts.StatusCode);
        _ = await WaitAsync(owner, $"/v1/access-populations/{populationId}/preview", static _ => true);
        using var accepted = await owner.PutAsJsonAsync($"/v1/access-populations/{populationId}/acceptance/{Guid.NewGuid()}",
            new { expected_revision = 2, attestation = "Observed population." });
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        _ = await WaitAsync(owner, $"/v1/access-populations/{populationId}/principals", static _ => true);
        return populationId;
    }

    static async Task<string> CreateTenantAsync(HttpClient client, string name)
    {
        using var created = await client.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}",
            new { name, slug = $"nhi-{Guid.NewGuid():N}"[..24] });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        return (await ReadAsync(created)).GetProperty("tenant_id").GetString()!;
    }

    /// <summary>Puts the founder on the team whose Compliance Lead role records and manages service identities.</summary>
    static async Task JoinPowerUsersTeamAsync(IServiceProvider services, HttpClient owner, string tenantId, string userId)
    {
        var tenant = Uuid.Parse(tenantId, CultureInfo.InvariantCulture);
        await TeamAuthorityE2ESupport.WaitForFounderAdministrationAsync(owner, tenant);
        await TeamAuthorityE2ESupport.WaitForPowerUsersTeamRoleAsync(owner, tenant);
        using var assigned = await MembershipRequests.AssignTeamMemberAsync(services, owner, tenant,
            BuiltInRbac.PowerUsersTeamId(tenant), RbacIds.Member(tenant, Uuid.Parse(userId, CultureInfo.InvariantCulture)));
        Assert.Equal(HttpStatusCode.OK, assigned.StatusCode);
    }

    static Task<string> PostWhenAuthorizedAsync(TenantHttpClient client, string path, object body,
        string idProperty) =>
        SendWhenAuthorizedAsync(() => client.PostAsJsonAsync(path, body), HttpStatusCode.Created, path, idProperty);

    static Task<string> PutWhenAuthorizedAsync(TenantHttpClient client, string path, object body,
        string idProperty) =>
        SendWhenAuthorizedAsync(() => client.PutAsJsonAsync(path, body), HttpStatusCode.OK, path, idProperty);

    /// <summary>Retries until the tenant bootstrap and permission backfills have landed.</summary>
    static async Task<string> SendWhenAuthorizedAsync(Func<Task<HttpResponseMessage>> send, HttpStatusCode success,
        string path, string idProperty)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await send();
            if (response.StatusCode == success)
                return (await ReadAsync(response)).GetProperty(idProperty).GetString()!;
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden or
                HttpStatusCode.Conflict, await response.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }
        throw new TimeoutException($"{path} never became authorized after tenant bootstrap.");
    }

    static async Task<JsonElement> WaitAsync(TenantHttpClient client, string path, Func<JsonElement, bool> condition)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync(path);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                var body = await ReadAsync(response);
                if (condition(body))
                    return body;
            }
            else
                Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            await Task.Delay(250);
        }
        throw new TimeoutException($"{path} did not reach the expected state.");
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
