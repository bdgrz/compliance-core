using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Badger;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Hosting;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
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
using Badger.Features.PolicyDistribution.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Rules;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Policies.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Work.Commands;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class PolicyDistributionE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    static readonly string Today = DateTime.UtcNow.ToString("yyyy-MM-dd",
        CultureInfo.InvariantCulture);

    [Fact]
    public async Task ShouldGovernPolicyDraftAndReconcileTrainingCampaignGivenStandaloneHost()
    {
        // Arrange
        await using var factory = E2EAppFactory.Create(broker);
        using var owner = factory.CreateClient();
        using var outsider = factory.CreateClient();
        await TenantInvitationTestSupport.LoginAsync(owner,
            $"policy-owner-{Guid.NewGuid():N}@example.com");
        await TenantInvitationTestSupport.LoginAsync(outsider,
            $"policy-outsider-{Guid.NewGuid():N}@example.com");
        var (tenantId, programId) = await CreateProgramAsync(owner);
        var ada = await RecordWorkerAsync(owner.ForTenant(tenantId), "Ada Lovelace", "E-1", "employee",
            "Engineering");
        await RecordWorkerAsync(owner.ForTenant(tenantId), "Bob Contractor", "C-1", "contractor", "Sales");
        var firstRoster = await FreezeRosterAsync(owner.ForTenant(tenantId));

        // Act
        var claimedPolicyId = Policy.IdFor(Uuid.Parse(tenantId.ToString(), System.Globalization.CultureInfo.InvariantCulture), Uuid.Parse(programId.ToString(), System.Globalization.CultureInfo.InvariantCulture), "POL-AC");
        using var created = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/policies/{claimedPolicyId}", new
        {
            program_id = programId,
            identifier = "pol-ac",
            content = Content("Access Control Policy"),
        }, cancellationToken: TestContext.Current.CancellationToken);
        var policyId = (await ReadAsync(created)).GetProperty("policy_id").GetString();
        using var selfReview = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/policies/{policyId}/reviews/{Guid.NewGuid()}", new { program_id = programId, expected_revision = 1, outcome = "accept", rationale = "Mine" }, cancellationToken: TestContext.Current.CancellationToken);
        using var outsiderRead = await outsider.ForTenant(tenantId).GetAsync($"/v1/policies/{policyId}?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
        var (otherTenantId, otherProgramId) = await CreateProgramAsync(owner);
        using var crossTenant = await owner.ForTenant(otherTenantId).GetAsync($"/v1/policies/{policyId}?program_id={otherProgramId}", Xunit.TestContext.Current.CancellationToken);
        await using var mcp = await McpScenario.ConnectAsync(owner,
            new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);
        _ = await mcp.When("bdgrz.policy.draft.revise", new Dictionary<string, object?>
        {
            ["command_id"] = Uuid.CreateVersion4(),
            ["tenant_id"] = tenantId,
            ["program_id"] = programId,
            ["policy_id"] = policyId,
            ["expected_revision"] = 1,
            ["content"] = Content("Access Control Policy (revised)"),
        }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
        using var policy = await owner.ForTenant(tenantId).GetAsync($"/v1/policies/{policyId}?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
        var policies = await WaitForAsync(owner.ForTenant(tenantId), $"/v1/policies?program_id={programId}",
            static body => Items(body).Any(item => item.GetProperty("revision").GetInt64() == 2));
        var requirement = await mcp.When("bdgrz.training_requirement.define",
            new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId,
                ["program_id"] = programId,
                ["requirement_id"] = TrainingRequirementIdentity.IdFor(Uuid.Parse(tenantId.ToString(), CultureInfo.InvariantCulture),
                    Uuid.Parse(programId.ToString(), CultureInfo.InvariantCulture), "SAT"),
                ["identifier"] = "SAT",
                ["content"] = new Dictionary<string, object?>
                {
                    ["course_name"] = "Security awareness",
                    ["audience_kind"] = "core_security",
                    ["delivery_source"] = "lms_export",
                },
            }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
        var requirementId = Assert.IsType<JsonElement>(requirement.StructuredJson)
            .GetProperty("result").GetProperty("requirement_id").GetString();
        var campaignId = Guid.NewGuid().ToString();
        using var launched = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/training-campaigns/{campaignId}", new
        {
            program_id = programId,
            requirement_id = requirementId,
            requirement_version = 1,
            roster_snapshot_id = firstRoster,
            due_on = DateTime.UtcNow.AddDays(30).ToString("yyyy-MM-dd",
                CultureInfo.InvariantCulture),
        }, cancellationToken: TestContext.Current.CancellationToken);
        var launchBody = await ReadAsync(launched);
        _ = await mcp.When("bdgrz.training_completion.record", new Dictionary<string, object?>
        {
            ["tenant_id"] = tenantId,
            ["program_id"] = programId,
            ["campaign_id"] = campaignId,
            ["command_id"] = Guid.NewGuid(),
            ["expected_campaign_revision"] = 1,
            ["person_id"] = ada,
            ["requirement_version"] = 1,
            ["completed_on"] = Today,
            ["source"] = "lms_export",
            ["evidence_reference"] = "lms-export.csv#2",
        }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
        using var wrongVersion = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/campaigns/{campaignId}/completions/{Guid.NewGuid()}", new
        {
            program_id = programId,
            expected_campaign_revision = 2,
            person_id = ada,
            requirement_version = 2,
            completed_on = Today,
            source = "manual",
            evidence_reference = "certificate.pdf",
        }, cancellationToken: TestContext.Current.CancellationToken);
        var cy = await RecordWorkerAsync(owner.ForTenant(tenantId), "Cy Joiner", "E-2", "employee",
            "Engineering");
        var secondRoster = await FreezeRosterAsync(owner.ForTenant(tenantId));
        using var reconciled = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/campaigns/{campaignId}/reconciliations/{Guid.NewGuid()}", new { program_id = programId, roster_snapshot_id = secondRoster, expected_revision = 2 }, cancellationToken: TestContext.Current.CancellationToken);
        var campaign = await WaitForAsync(owner.ForTenant(tenantId), $"/v1/campaigns/{campaignId}?program_id={programId}",
            static body => body.GetProperty("totals").GetProperty("satisfied").GetInt32() == 1);
        var campaigns = await WaitForAsync(owner.ForTenant(tenantId), $"/v1/campaigns?program_id={programId}",
            static body => Items(body).Any());
        using var outsiderCampaign = await outsider.ForTenant(tenantId).GetAsync($"/v1/campaigns/{campaignId}?program_id={programId}", Xunit.TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, selfReview.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, outsiderRead.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, crossTenant.StatusCode);
        var policyBody = await ReadAsync(policy);
        Assert.Equal(2, policyBody.GetProperty("revision").GetInt64());
        Assert.Equal("draft", policyBody.GetProperty("status").GetString());
        Assert.Equal("POL-AC", Items(policies).Single().GetProperty("identifier").GetString());
        Assert.Equal(HttpStatusCode.OK, launched.StatusCode);
        Assert.Equal(2, launchBody.GetProperty("audience_count").GetInt32());
        Assert.Equal(HttpStatusCode.Conflict, wrongVersion.StatusCode);
        var reconciliation = await ReadAsync(reconciled);
        var amendment = Assert.Single(reconciliation.GetProperty("amendments").EnumerateArray());
        Assert.Equal(cy, amendment.GetProperty("person_id").GetString());
        Assert.Equal("joiner", amendment.GetProperty("reason").GetString());
        var totals = campaign.GetProperty("totals");
        Assert.Equal(3, totals.GetProperty("population").GetInt32());
        Assert.Equal(1, totals.GetProperty("satisfied").GetInt32());
        Assert.Equal(campaignId, Items(campaigns).Single().GetProperty("campaign_id").GetString());
        Assert.Equal(HttpStatusCode.NotFound, outsiderCampaign.StatusCode);
    }

    [Fact]
    public async Task ShouldReturnTransientListLagAndRecoverGivenSplitWorkerRestart()
    {
        // Arrange
        var applicationName = $"compliance-policy-split-{Guid.NewGuid():N}";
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
            $"policy-split-{Guid.NewGuid():N}@example.com");
        var (tenantId, programId) = await CreateProgramAsync(owner);
        _ = await WaitForAsync(owner.ForTenant(tenantId), $"/v1/policies?program_id={programId}", static _ => true);
        await worker.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);

        // Act
        var claimedPolicyId = Policy.IdFor(Uuid.Parse(tenantId.ToString(), System.Globalization.CultureInfo.InvariantCulture), Uuid.Parse(programId.ToString(), System.Globalization.CultureInfo.InvariantCulture), "POL-SPLIT");
        using var created = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/policies/{claimedPolicyId}", new
        {
            program_id = programId,
            identifier = "POL-SPLIT",
            content = Content("Split host policy"),
        }, cancellationToken: TestContext.Current.CancellationToken);
        var policyId = (await ReadAsync(created)).GetProperty("policy_id").GetString();
        using var source = await owner.ForTenant(tenantId).GetAsync($"/v1/policies/{policyId}?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
        using var lagged = await owner.ForTenant(tenantId).GetAsync($"/v1/policies?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
        using var restarted = BuildWorker(applicationName);
        await restarted.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        try
        {
            var recovered = await WaitForAsync(owner.ForTenant(tenantId), $"/v1/policies?program_id={programId}",
                static body => Items(body).Any());

            // Assert
            Assert.Equal(HttpStatusCode.OK, created.StatusCode);
            Assert.Equal(HttpStatusCode.OK, source.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, lagged.StatusCode);
            Assert.Equal("true", lagged.Headers.GetValues("Portia-Transient").Single());
            Assert.Equal(policyId, Items(recovered).Single().GetProperty("policy_id").GetString());
        }
        finally
        {
            await restarted.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        }
    }

    static Dictionary<string, object?> Content(string title) => new()
    {
        ["title"] = title,
        ["purpose"] = "Govern access to in-scope systems",
        ["audience_kind"] = "core_security",
        ["review_cadence_months"] = 12,
        ["body"] = "Access is granted by least privilege and reviewed quarterly.",
        ["owner_reference"] = "Security lead",
        ["applicability"] = new[]
        {
            new Dictionary<string, object?>
            {
                ["subject_type"] = "process",
                ["subject"] = "Quarterly access review",
            },
        },
    };

    static JsonElement.ArrayEnumerator Items(JsonElement page) =>
        page.GetProperty("items").EnumerateArray();

    static async Task<(Guid TenantId, Guid ProgramId)> CreateProgramAsync(HttpClient owner)
    {
        using var tenant = await owner.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
        {
            name = "Policy tenant",
            slug = $"policy-{Guid.NewGuid():N}"[..24],
        });
        Assert.Equal(HttpStatusCode.Created, tenant.StatusCode);
        var tenantId = Guid.Parse((await ReadAsync(tenant)).GetProperty("tenant_id").GetString()!);
        await TeamAuthorityE2ESupport.WaitForFounderAdministrationAsync(owner, tenantId);
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var program = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/programs/{Uuid.CreateVersion4()}",
                new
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
                return (tenantId, Guid.Parse((await ReadAsync(program)).GetProperty("program_id")
                    .GetString()!));
            Assert.True(program.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                await program.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }
        throw new TimeoutException("Program creation never became authorized after tenant bootstrap.");
    }

    /// <summary>Records a person and work relationship once workforce access has been granted.</summary>
    static async Task<string> RecordWorkerAsync(TenantHttpClient owner, string name,
        string workerId, string workerType, string department)
    {
        string? personId = null;
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (personId is null && DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.PutAsJsonAsync($"/v1/people/{Uuid.CreateVersion4()}",
                new { display_name = name });
            if (response.StatusCode == HttpStatusCode.OK)
                personId = (await ReadAsync(response)).GetProperty("person_id").GetString();
            else
            {
                Assert.True(response.StatusCode is HttpStatusCode.NotFound or
                    HttpStatusCode.Forbidden, await response.Content.ReadAsStringAsync());
                await Task.Delay(250);
            }
        }
        Assert.NotNull(personId);
        using var job = await owner.PostAsJsonAsync("/v1/work-relationships", new
        {
            person_id = personId,
            source_worker_id = workerId,
            worker_type = workerType,
            lifecycle_status = "active",
            start_date = Today,
            department,
        });
        Assert.Equal(HttpStatusCode.Created, job.StatusCode);
        var relationshipId = (await ReadAsync(job)).GetProperty("relationship_id").GetString();
        _ = await WaitForAsync(owner, $"/v1/people/{personId}?minimum_revision=1",
            static _ => true);
        _ = await WaitForAsync(owner,
            $"/v1/work-relationships/{relationshipId}?minimum_revision=1", static _ => true);
        return personId;
    }

    /// <summary>Freezes the roster once the workforce projections have reached their sources.</summary>
    static async Task<string> FreezeRosterAsync(TenantHttpClient owner)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.PostAsJsonAsync("/v1/workforce-roster-snapshots",
                new { });
            if (response.StatusCode == HttpStatusCode.OK)
                return (await ReadAsync(response)).GetProperty("snapshot_id").GetString()!;
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            await Task.Delay(250);
        }
        throw new TimeoutException("The workforce roster never froze.");
    }

    /// <summary>Retries transient projection lag until the body satisfies the condition.</summary>
    static async Task<JsonElement> WaitForAsync(TenantHttpClient client, string path,
        Func<JsonElement, bool> condition)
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
