using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Badger;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Hosting;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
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
using Badger.Features.Boundaries.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.E2E;

/// <summary>
///     M0-A05 spike: a projection-derived read never returns an older successful view, recovers
///     after projection catch-up, and never discloses one client organization's projection through
///     another organization's route, in both standalone and split API/worker hosts.
/// </summary>
[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class ProjectionReadConsistencyE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldNeverReturnStaleProjectionOrCrossTenantRowsGivenStandaloneOrSplitHost(
        bool splitHosts)
    {
        // Arrange
        var applicationName = $"compliance-projection-read-{Guid.NewGuid():N}";
        IHost? worker = null;
        IHost? restartedWorker = null;
        var workerStopped = false;
        if (splitHosts)
        {
            worker = BuildWorker(applicationName);
            await worker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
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
            using (var outsider = factory.CreateClient())
            {
                await TenantInvitationTestSupport.LoginAsync(owner,
                    $"projection-owner-{Guid.NewGuid():N}@example.com");
                await TenantInvitationTestSupport.LoginAsync(outsider,
                    $"projection-outsider-{Guid.NewGuid():N}@example.com");
                var tenantA = await CreateTenantAsync(owner, "Projection client A");
                var tenantB = await CreateTenantAsync(owner, "Projection client B");
                var applicationId = await PutUntilOkAsync(owner.ForTenant(tenantA), "/v1/applications",
                    new { name = "Payroll", purpose = "Run payroll" }, "application_id");
                await TeamAuthorityE2ESupport.WaitForFounderAdministrationAsync(owner, tenantA);
                var programId = await PutUntilOkAsync(owner.ForTenant(tenantA),
                    "/v1/programs", new
                    {
                        name = "Projection program",
                        plan = new
                        {
                            target_readiness_date = "2027-01-31",
                            target_type_i_as_of_date = "2027-03-31",
                            target_type_ii_start_date = "2027-04-01",
                            target_type_ii_end_date = "2028-03-31",
                            readiness_advisor = "Advisor",
                            audit_firm = (string?)null,
                        },
                    }, "program_id");
                _ = await WaitForOkAsync(owner.ForTenant(tenantA), $"/v1/application-boundary-references?application_id={applicationId}");
                _ = await WaitForOkAsync(owner.ForTenant(tenantB), "/v1/applications");
                if (worker is not null)
                {
                    await worker.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                    workerStopped = true;
                }

                // Act
                using var boundaryResponse = await owner.ForTenant(tenantA).PutAsJsonAsync(
                    $"/v1/programs/{programId}/boundary",
                    new { content = BoundaryContent(applicationId) }, Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, boundaryResponse.StatusCode);
                var boundaryId = (await ReadAsync(boundaryResponse))
                    .GetProperty("boundary_id").GetString()!;
                if (splitHosts)
                {
                    using var pending = await owner.ForTenant(tenantA).GetAsync($"/v1/application-boundary-references?application_id={applicationId}", Xunit.TestContext.Current.CancellationToken);
                    AssertTransientConflict(pending);
                    restartedWorker = BuildWorker(applicationName);
                    await restartedWorker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                }

                JsonElement? caughtUp = null;
                var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
                while (caughtUp is null && DateTimeOffset.UtcNow < deadline)
                {
                    using var response = await owner.ForTenant(tenantA).GetAsync($"/v1/application-boundary-references?application_id={applicationId}", Xunit.TestContext.Current.CancellationToken);
                    if (response.StatusCode == HttpStatusCode.Conflict)
                    {
                        AssertTransientConflict(response);
                        await Task.Delay(100, TestContext.Current.CancellationToken);
                        continue;
                    }
                    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                    var page = await ReadAsync(response);
                    Assert.Contains(page.GetProperty("items").EnumerateArray(),
                        item => item.GetProperty("boundary_id").GetString() == boundaryId);
                    caughtUp = page;
                }

                // Assert
                Assert.True(caughtUp is not null,
                    "The boundary-reference projection did not catch up before the deadline.");
                using (var crossTenantReferences = await owner.ForTenant(tenantB).GetAsync(
                           $"/v1/application-boundary-references?application_id={applicationId}", Xunit.TestContext.Current.CancellationToken))
                using (var crossTenantApplication = await owner.ForTenant(tenantB).GetAsync(
                           $"/v1/applications/{applicationId}", Xunit.TestContext.Current.CancellationToken))
                using (var absentInTenantB = await owner.ForTenant(tenantB).GetAsync(
                           $"/v1/application-boundary-references?application_id={Guid.NewGuid()}", Xunit.TestContext.Current.CancellationToken))
                using (var tenantBApplications = await owner.ForTenant(tenantB).GetAsync("/v1/applications", Xunit.TestContext.Current.CancellationToken))
                using (var outsiderReferences = await outsider.ForTenant(tenantA).GetAsync($"/v1/application-boundary-references?application_id={applicationId}", Xunit.TestContext.Current.CancellationToken))
                using (var unknownTenantReferences = await outsider.ForTenant(Guid.NewGuid()).GetAsync(
                           $"/v1/application-boundary-references?application_id={applicationId}", Xunit.TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.NotFound, crossTenantReferences.StatusCode);
                    Assert.Equal(HttpStatusCode.NotFound, crossTenantApplication.StatusCode);
                    Assert.Equal(absentInTenantB.StatusCode, crossTenantReferences.StatusCode);
                    var absentProblem = await ReadAsync(absentInTenantB);
                    var crossTenantProblem = await ReadAsync(crossTenantReferences);
                    Assert.Equal(absentProblem.GetProperty("title").GetString(),
                        crossTenantProblem.GetProperty("title").GetString());
                    Assert.Equal(absentProblem.GetProperty("detail").GetString(),
                        crossTenantProblem.GetProperty("detail").GetString());
                    Assert.Equal(HttpStatusCode.OK, tenantBApplications.StatusCode);
                    Assert.Empty((await ReadAsync(tenantBApplications))
                        .GetProperty("items").EnumerateArray());
                    Assert.Equal(HttpStatusCode.NotFound, outsiderReferences.StatusCode);
                    Assert.Equal(unknownTenantReferences.StatusCode, outsiderReferences.StatusCode);
                    var unknownProblem = await ReadAsync(unknownTenantReferences);
                    var outsiderProblem = await ReadAsync(outsiderReferences);
                    Assert.Equal(unknownProblem.GetProperty("title").GetString(),
                        outsiderProblem.GetProperty("title").GetString());
                    Assert.Equal(unknownProblem.GetProperty("detail").GetString(),
                        outsiderProblem.GetProperty("detail").GetString());
                }
                await using (var mcp = await McpScenario.ConnectAsync(owner,
                                 new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
                {
                    _ = await mcp.When("bdgrz.application.boundary_references.list",
                        new Dictionary<string, object?>
                        {
                            ["tenant_id"] = tenantB,
                            ["application_id"] = applicationId,
                        }, Xunit.TestContext.Current.CancellationToken).ExpectFailure("NotFound");
                    _ = await mcp.When("bdgrz.application.boundary_references.list",
                        new Dictionary<string, object?>
                        {
                            ["tenant_id"] = tenantA,
                            ["application_id"] = applicationId,
                        }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
                }
                await using (var mcp = await McpScenario.ConnectAsync(outsider,
                                 new Uri(outsider.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
                {
                    _ = await mcp.When("bdgrz.application.boundary_references.list",
                        new Dictionary<string, object?>
                        {
                            ["tenant_id"] = tenantA,
                            ["application_id"] = applicationId,
                        }, Xunit.TestContext.Current.CancellationToken).ExpectFailure("NotFound");
                }
            }
        }
        finally
        {
            if (restartedWorker is not null)
            {
                await restartedWorker.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                restartedWorker.Dispose();
            }
            if (worker is not null)
            {
                if (!workerStopped)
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

    static void AssertTransientConflict(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("true", response.Headers.GetValues("Portia-Transient").Single());
    }

    static async Task<string> CreateTenantAsync(HttpClient owner, string name)
    {
        using var response = await owner.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
        {
            name,
            slug = $"projection-{Guid.NewGuid():N}"[..24],
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadAsync(response)).GetProperty("tenant_id").GetString()!;
    }

    static async Task<string> PutUntilOkAsync(TenantHttpClient client, string path, object body,
        string idProperty)
    {
        var resourceId = Guid.NewGuid();
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.PutAsJsonAsync($"{path}/{resourceId}", body);
            if (response.StatusCode == HttpStatusCode.OK)
                return (await ReadAsync(response)).GetProperty(idProperty).GetString()!;
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                await response.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }
        throw new TimeoutException($"PUT {path} remained unauthorized after bootstrap.");
    }

    static async Task<JsonElement> WaitForOkAsync(TenantHttpClient client, string path)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync(path);
            if (response.StatusCode == HttpStatusCode.OK)
                return await ReadAsync(response);
            Assert.True(response.StatusCode is HttpStatusCode.NotFound
                    or HttpStatusCode.Forbidden or HttpStatusCode.Conflict,
                await response.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }
        throw new TimeoutException($"GET {path} did not succeed before the deadline.");
    }

    static object BoundaryContent(string applicationId) => new
    {
        statement = "Projection consistency boundary.",
        engagement_stage = "readiness",
        trust_services_categories = new[] { "security" },
        entries = new[]
        {
            new
            {
                entry_id = Guid.NewGuid(),
                kind = "inclusion",
                subject_type = "application",
                subject = "Payroll",
                governed_record_id = applicationId,
                owner_reference = "Operations",
                rationale = "Declared in scope for the projection spike.",
                unresolved = false,
            },
        },
    };

    static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();
}
