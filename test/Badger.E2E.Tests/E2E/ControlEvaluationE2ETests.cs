using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Badger.Features.AccessControl.Models;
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
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Processes;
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
using Badger;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Controls.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Incidents.Commands;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.E2E;

/// <summary>
///     Drives R2-05b, R2-05c, and R2-05d over HTTP against the broker: a frozen procedure, a
///     material deviation, blocked self-review, and the reactor that routes the deviation into an
///     owned finding, in both standalone and split API/worker hosts.
/// </summary>
[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class ControlEvaluationE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRouteMaterialDeviationToFindingGivenSubmittedEvaluation(
        bool splitHosts)
    {
        // Arrange
        var applicationName = $"compliance-evaluations-{Guid.NewGuid():N}";
        using var worker = splitHosts ? BuildWorker(applicationName) : null;
        if (worker is not null)
            await worker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        await using var factory = E2EAppFactory.Create(broker, applicationName);
        var (ownerClient, outsiderClient) = ControlOperationE2ETests.CreateClients(factory,
            splitHosts);
        using var owner = ownerClient;
        using var outsider = outsiderClient;
        var ownerUserId = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(owner,
            $"evaluation-owner-{Guid.NewGuid():N}@example.com"), CultureInfo.InvariantCulture);
        await TenantInvitationTestSupport.LoginAsync(outsider,
            $"evaluation-outsider-{Guid.NewGuid():N}@example.com");
        var (tenantId, programId) = await ControlOperationE2ETests.CreateProgramAsync(owner);
        var tenant = Uuid.Parse(tenantId.ToString(), CultureInfo.InvariantCulture);
        var program = Uuid.Parse(programId.ToString(), CultureInfo.InvariantCulture);
        var ownerMemberId = RbacIds.Member(tenant, ownerUserId);
        var controlId = ControlDraft.IdFor(tenant, program, "AC-E2E");
        await ControlOperationE2ETests.SeedApprovedControlAsync(factory, tenant, program,
            controlId, ownerMemberId, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-60));

        using var defined = await owner.ForTenant(tenantId).PostAsJsonAsync($"/v1/controls/{controlId}/evaluation-plan/versions", new
        {
            program_id = programId,
            control_version_id = ControlVersionIds.Initial(controlId),
            expected_version = 0,
            objective = "Confirm that leavers lose access.",
            steps = new[]
            {
                new
                {
                    assertion = "implementation",
                    method = "reperformance",
                    inspected_items = new[]
                    {
                        new { kind = "artifact", reference = "exports/q3.csv", version = "sha256:1" },
                    },
                    expected_condition = "Every leaver was removed.",
                },
            },
            tester_independence_required = false,
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, defined.StatusCode);
        var planVersionId = (await ControlOperationE2ETests.ReadAsync(defined))
            .GetProperty("plan_version_id").GetString();

        // Act
        using var start = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/control-evaluations/{Guid.NewGuid()}", new
        {
            program_id = programId,
            control_id = controlId,
            plan_version_id = planVersionId,
        }, cancellationToken: TestContext.Current.CancellationToken);
        var started = await ControlOperationE2ETests.ReadAsync(start);
        var evaluationId = started.GetProperty("evaluation_id").GetString();
        var stepId = started.GetProperty("steps")[0].GetProperty("step_id").GetString();
        using var record = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/evaluations/{evaluationId}/steps/{stepId}/results/{Guid.NewGuid()}", new
        {
            program_id = programId,
            expected_revision = 1,
            result = "not_met",
            rationale = "Two leavers were still active.",
            inspected_items = new[]
                {
                    new { kind = "artifact", reference = "exports/q3.csv", version = "sha256:1" },
                },
            deviation_classification = "material",
            deviation_description = "Two leavers kept access.",
        }, cancellationToken: TestContext.Current.CancellationToken);
        using var submit = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/evaluations/{evaluationId}/submissions/{Guid.NewGuid()}", new
        {
            program_id = programId,
            expected_revision = 2,
            conclusions = new[]
            {
                new { assertion = "design", conclusion = "not_tested", rationale = "Out of scope." },
                new
                {
                    assertion = "implementation",
                    conclusion = "ineffective",
                    rationale = "Leavers kept access.",
                },
                new
                {
                    assertion = "evidence_sufficiency",
                    conclusion = "not_tested",
                    rationale = "Out of scope.",
                },
            },
        }, cancellationToken: TestContext.Current.CancellationToken);
        using var selfReview = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/evaluations/{evaluationId}/reviews/{Guid.NewGuid()}", new { program_id = programId, expected_revision = 3, decision = "accepted", rationale = "Mine." }, cancellationToken: TestContext.Current.CancellationToken);
        var findings = await ControlOperationE2ETests.WaitForAsync(owner.ForTenant(tenantId),
            $"/v1/findings?program_id={programId}", page => page.GetProperty("items").GetArrayLength() > 0);
        var routed = await ControlOperationE2ETests.WaitForAsync(owner.ForTenant(tenantId), $"/v1/control-evaluations/{evaluationId}?program_id={programId}&control_id={controlId}", body =>
            body.GetProperty("deviations")[0].GetProperty("status").GetString() ==
            "routed_to_finding");
        using var outsiderRead = await outsider.ForTenant(tenantId).GetAsync($"/v1/control-evaluations/{evaluationId}?program_id={programId}&control_id={controlId}", Xunit.TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, start.StatusCode);
        Assert.Equal(HttpStatusCode.OK, record.StatusCode);
        Assert.Equal(HttpStatusCode.OK, submit.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, selfReview.StatusCode);
        var finding = Assert.Single(findings.GetProperty("items").EnumerateArray());
        Assert.Equal("evaluation_deviation",
            finding.GetProperty("source").GetProperty("kind").GetString());
        Assert.Equal(ownerMemberId.ToString(), finding.GetProperty("owner_member_id").GetString());
        Assert.Equal("ineffective",
            routed.GetProperty("submissions")[0].GetProperty("overall").GetString());
        Assert.True(outsiderRead.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden);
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
}
