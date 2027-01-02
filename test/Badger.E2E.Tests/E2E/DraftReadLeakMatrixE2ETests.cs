using Cntryl.Portia;
using Badger.Tests.Testing;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Badger;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Hosting;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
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
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Workforce.Models;
namespace Badger.Tests.E2E;

/// <summary>
///     EN-01: current control, commitment, and risk drafts and their history stay in
///     the requested tenant and program over HTTP and MCP in both host modes.
/// </summary>
[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class DraftReadLeakMatrixE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldScopeDraftAndHistoryReadsGivenTwoPopulatedTenants(bool splitHosts)
    {
        // Arrange
        var applicationName = $"compliance-draft-read-{Guid.NewGuid():N}";
        using var worker = splitHosts ? BuildWorker(applicationName) : null;
        if (worker is not null)
            await worker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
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
                    $"draft-matrix-owner-{Guid.NewGuid():N}@example.com");
                await TenantInvitationTestSupport.LoginAsync(outsider,
                    $"draft-matrix-outsider-{Guid.NewGuid():N}@example.com");
                var first = await SeedAsync(owner, "A");
                var second = await SeedAsync(owner, "B");
                await using var mcp = await McpScenario.ConnectAsync(owner,
                    new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);
                await using var outsiderMcp = await McpScenario.ConnectAsync(outsider,
                    new Uri(outsider.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);

                // Act: collect every positive read, cursor transplant, and denial probe.
                var listWalks = new List<ListWalk>();
                var exactReads = new List<ExactRead>();
                foreach (var seed in new[] { first, second })
                {
                    foreach (var spec in ListSpecs(seed))
                    {
                        listWalks.Add(await WalkHttpPagesAsync(owner, spec));
                        listWalks.Add(await WalkMcpPagesAsync(mcp, spec));
                    }
                    foreach (var spec in ExactSpecs(seed))
                    {
                        exactReads.Add(new(spec, "HTTP", await ReadHttpAsync(owner.ForTenant(spec.Seed.TenantId), spec.Path)));
                        exactReads.Add(new(spec, "MCP",
                            await ReadToolAsync(mcp, spec.Tool, spec.Args)));
                    }
                }
                var transplants = new List<ProbeResult>();
                foreach (var spec in ListSpecs(first))
                {
                    var foreign = ListSpecs(second).Single(other => other.Tool == spec.Tool);
                    transplants.Add(await ProbeCursorTransplantAsync(owner, mcp, spec, foreign));
                }
                var ownerProbes = new List<ProbeResult>();
                foreach (var probe in DenialProbes(first, second))
                    ownerProbes.Add(await RunProbeAsync(owner, mcp, probe));
                var outsiderProbes = new List<ProbeResult>();
                foreach (var probe in ListSpecs(second).Select(spec => spec.AsProbe("outsider"))
                             .Concat(ExactSpecs(second).Select(spec => spec.AsProbe("outsider"))))
                    outsiderProbes.Add(await RunProbeAsync(outsider, outsiderMcp, probe));

                // Assert: every populated list is exhausted, including an empty terminal page.
                Assert.Equal(2 * 2 * 6, listWalks.Count);
                foreach (var walk in listWalks)
                    AssertWalk(walk);
                Assert.Equal(2 * 2 * 6, exactReads.Count);
                foreach (var read in exactReads)
                    AssertExact(read);
                foreach (var result in transplants)
                    AssertDenied(result, HttpStatusCode.BadRequest, "Validation");
                // A member of both tenants cannot swap tenant, program, or record IDs.
                Assert.Equal(6 + 3 + 12 + 12, ownerProbes.Count);
                foreach (var result in ownerProbes)
                    AssertDenied(result, HttpStatusCode.NotFound, "NotFound");
                Assert.Equal(12, outsiderProbes.Count);
                foreach (var result in outsiderProbes)
                    AssertDenied(result, HttpStatusCode.NotFound, "NotFound");
            }
        }
        finally
        {
            if (worker is not null)
                await worker.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task ShouldReplayControlDraftHistoryAfterWorkerRestartGivenTwoTenants()
    {
        // Arrange: seed one control in each tenant, then stop the projection worker.
        var applicationName = $"control-draft-replay-{Guid.NewGuid():N}";
        var worker = BuildWorker(applicationName);
        await worker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        try
        {
            await using var factory = E2EAppFactory.Create(broker, applicationName);
            var previousMode = TestHostMode.Current;
            HttpClient owner;
            try
            {
                TestHostMode.Set("api");
                owner = factory.CreateClient();
            }
            finally
            {
                TestHostMode.Set(previousMode);
            }

            using (owner)
            {
                await TenantInvitationTestSupport.LoginAsync(owner,
                    $"control-replay-owner-{Guid.NewGuid():N}@example.com");
                var first = await SeedControlAsync(owner, "A");
                var second = await SeedControlAsync(owner, "B");
                await worker.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);

                // Act: append the third revision to both tenant streams with no projector running.
                foreach (var scope in new[] { first, second })
                {
                    using var revised = await owner.ForTenant(scope.TenantId).PutAsJsonAsync(scope.DraftPath, new
                    {
                        command_id = Guid.NewGuid(),
                        program_id = scope.ProgramId,
                        expected_revision = 2,
                        content = ControlContent($"Control {scope.Label} after worker restart"),
                    }, cancellationToken: TestContext.Current.CancellationToken);
                    Assert.Equal(HttpStatusCode.OK, revised.StatusCode);
                    using var stale = await owner.ForTenant(scope.TenantId).GetAsync(scope.DraftPath +
                        $"?program_id={scope.ProgramId}&minimum_revision=3", Xunit.TestContext.Current.CancellationToken);
                    Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
                }

                var stoppedWorker = worker;
                worker = BuildWorker(applicationName);
                stoppedWorker.Dispose();
                await worker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);

                // Assert: HTTP and MCP current/history reads catch up without crossing tenants.
                await using var mcp = await McpScenario.ConnectAsync(owner,
                    new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);
                foreach (var scope in new[] { first, second })
                {
                    var currentPath = scope.DraftPath + $"?program_id={scope.ProgramId}&minimum_revision=3";
                    await WaitForHttpAsync(owner.ForTenant(scope.TenantId), currentPath);
                    var current = await ReadHttpAsync(owner.ForTenant(scope.TenantId), currentPath);
                    Assert.Equal(scope.TenantId.ToString(),
                        current.GetProperty("tenant_id").GetString());
                    Assert.Equal(scope.ProgramId.ToString(),
                        current.GetProperty("program_id").GetString());
                    Assert.Equal(scope.ControlId.ToString(),
                        current.GetProperty("control_id").GetString());
                    Assert.Equal(3, current.GetProperty("revision").GetInt64());
                    Assert.Equal($"Control {scope.Label} after worker restart",
                        current.GetProperty("content").GetProperty("title").GetString());

                    var currentMcp = await ReadToolAsync(mcp, "bdgrz.control.draft.get",
                        new Dictionary<string, object?>
                        {
                            ["tenant_id"] = scope.TenantId,
                            ["program_id"] = scope.ProgramId,
                            ["control_id"] = scope.ControlId,
                            ["minimum_revision"] = 3,
                        });
                    Assert.Equal(scope.TenantId.ToString(),
                        currentMcp.GetProperty("tenant_id").GetString());
                    Assert.Equal(scope.ControlId.ToString(),
                        currentMcp.GetProperty("control_id").GetString());
                    Assert.Equal(3, currentMcp.GetProperty("revision").GetInt64());

                    var historyPath = $"/v1/controls/{scope.ControlId}/draft-revisions" +
                        $"?program_id={scope.ProgramId}&minimum_control_draft_revision=3";
                    await WaitForHttpAsync(owner.ForTenant(scope.TenantId), historyPath);
                    var history = (await ReadHttpAsync(owner.ForTenant(scope.TenantId), historyPath))
                        .GetProperty("items").EnumerateArray().ToArray();
                    AssertControlReplayHistory(history, scope);
                    var historyMcp = await ReadToolAsync(mcp,
                        "bdgrz.control.draft.revisions.list", new Dictionary<string, object?>
                        {
                            ["tenant_id"] = scope.TenantId,
                            ["program_id"] = scope.ProgramId,
                            ["control_id"] = scope.ControlId,
                            ["minimum_control_draft_revision"] = 3,
                        });
                    AssertControlReplayHistory(historyMcp.GetProperty("items")
                        .EnumerateArray().ToArray(), scope);
                }
            }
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

    [Fact]
    public async Task ShouldReplayCommitmentAndRiskDraftHistoryAfterWorkerRestartGivenTwoTenants()
    {
        // Arrange: seed two populated tenants and stop the projection worker.
        var applicationName = $"commitment-risk-replay-{Guid.NewGuid():N}";
        var worker = BuildWorker(applicationName);
        await worker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        try
        {
            await using var factory = E2EAppFactory.Create(broker, applicationName);
            var previousMode = TestHostMode.Current;
            HttpClient owner;
            try
            {
                TestHostMode.Set("api");
                owner = factory.CreateClient();
            }
            finally
            {
                TestHostMode.Set(previousMode);
            }

            using (owner)
            {
                await TenantInvitationTestSupport.LoginAsync(owner,
                    $"commitment-risk-replay-owner-{Guid.NewGuid():N}@example.com");
                var first = await SeedAsync(owner, "Commitment-Risk-A");
                var second = await SeedAsync(owner, "Commitment-Risk-B");
                await worker.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);

                // Act: append Commitment and Risk revisions while the projector is stopped.
                foreach (var scope in new[] { first, second })
                {
                    using var commitment = await CommitmentHttpRequests.ReviseAsync(owner, $"{scope.TenantId}",
                        $"{scope.ProgramId}", $"{scope.Commitments[0]}", new
                        {
                            expected_revision = 2,
                            statement = $"Commitment {scope.Label} after worker restart",
                            context = "Recorded while projection worker is stopped",
                            source_reference = "Contract section 7",
                        });
                    Assert.Equal(HttpStatusCode.OK, commitment.StatusCode);
                    using var staleCommitment = await owner.ForTenant(scope.TenantId).GetAsync($"/v1/commitment-drafts/{scope.Commitments[0]}?program_id={scope.ProgramId}&minimum_revision=3", Xunit.TestContext.Current.CancellationToken);
                    Assert.Equal(HttpStatusCode.Conflict, staleCommitment.StatusCode);

                    using var risk = await owner.ForTenant(scope.TenantId).PutAsJsonAsync($"/v1/risks/{scope.Risks[0]}/draft", new
                    {
                        command_id = Guid.NewGuid(),
                        program_id = scope.ProgramId,
                        expected_revision = 2,
                        title = $"Risk {scope.Label} after worker restart",
                        scenario = "Provider outage continues while worker is stopped",
                        potential_effect = "Service requests remain unavailable",
                        source_note = "Observed during projection recovery test",
                    }, cancellationToken: TestContext.Current.CancellationToken);
                    Assert.Equal(HttpStatusCode.OK, risk.StatusCode);
                    using var staleRisk = await owner.ForTenant(scope.TenantId).GetAsync($"/v1/risks/{scope.Risks[0]}/draft?program_id={scope.ProgramId}&minimum_revision=3", Xunit.TestContext.Current.CancellationToken);
                    Assert.Equal(HttpStatusCode.Conflict, staleRisk.StatusCode);
                }

                // Act: start a fresh worker under the same identity to resume its checkpoints.
                var stoppedWorker = worker;
                worker = BuildWorker(applicationName);
                stoppedWorker.Dispose();
                await worker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);

                // Assert: each tenant reads only its own current records and complete histories.
                await using var mcp = await McpScenario.ConnectAsync(owner,
                    new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);
                foreach (var scope in new[] { first, second })
                {
                    await WaitForHttpAsync(owner.ForTenant(scope.TenantId), $"/v1/commitment-drafts/{scope.Commitments[0]}?program_id={scope.ProgramId}&minimum_revision=3");
                    await WaitForHttpAsync(owner.ForTenant(scope.TenantId), $"/v1/risks/{scope.Risks[0]}/draft?program_id={scope.ProgramId}&minimum_revision=3");
                    var commitmentCurrent = await ReadHttpAsync(owner.ForTenant(scope.TenantId), $"/v1/commitment-drafts/{scope.Commitments[0]}?program_id={scope.ProgramId}&minimum_revision=3");
                    var riskCurrent = await ReadHttpAsync(owner.ForTenant(scope.TenantId), $"/v1/risks/{scope.Risks[0]}/draft?program_id={scope.ProgramId}&minimum_revision=3");
                    Assert.Equal(scope.TenantId.ToString(),
                        commitmentCurrent.GetProperty("tenant_id").GetString());
                    Assert.Equal(scope.ProgramId.ToString(),
                        commitmentCurrent.GetProperty("program_id").GetString());
                    Assert.Equal(scope.Commitments[0].ToString(),
                        commitmentCurrent.GetProperty("draft_id").GetString());
                    Assert.Equal(3, commitmentCurrent.GetProperty("revision").GetInt64());
                    Assert.Equal($"Commitment {scope.Label} after worker restart",
                        commitmentCurrent.GetProperty("statement").GetString());
                    Assert.Equal(scope.TenantId.ToString(),
                        riskCurrent.GetProperty("tenant_id").GetString());
                    Assert.Equal(scope.ProgramId.ToString(),
                        riskCurrent.GetProperty("program_id").GetString());
                    Assert.Equal(scope.Risks[0].ToString(),
                        riskCurrent.GetProperty("risk_id").GetString());
                    Assert.Equal(3, riskCurrent.GetProperty("revision").GetInt64());
                    Assert.Equal($"Risk {scope.Label} after worker restart",
                        riskCurrent.GetProperty("content").GetProperty("title").GetString());

                    var mcpCommitment = await ReadToolAsync(mcp, "bdgrz.commitment.draft.get",
                        new Dictionary<string, object?>
                        {
                            ["tenant_id"] = scope.TenantId,
                            ["program_id"] = scope.ProgramId,
                            ["draft_id"] = scope.Commitments[0],
                            ["minimum_revision"] = 3,
                        });
                    var mcpRisk = await ReadToolAsync(mcp, "bdgrz.risk.draft.get",
                        new Dictionary<string, object?>
                        {
                            ["tenant_id"] = scope.TenantId,
                            ["program_id"] = scope.ProgramId,
                            ["risk_id"] = scope.Risks[0],
                            ["minimum_revision"] = 3,
                        });
                    Assert.Equal(scope.TenantId.ToString(),
                        mcpCommitment.GetProperty("tenant_id").GetString());
                    Assert.Equal(scope.Commitments[0].ToString(),
                        mcpCommitment.GetProperty("draft_id").GetString());
                    Assert.Equal(3, mcpCommitment.GetProperty("revision").GetInt64());
                    Assert.Equal($"Commitment {scope.Label} after worker restart",
                        mcpCommitment.GetProperty("statement").GetString());
                    Assert.Equal(scope.TenantId.ToString(),
                        mcpRisk.GetProperty("tenant_id").GetString());
                    Assert.Equal(scope.Risks[0].ToString(),
                        mcpRisk.GetProperty("risk_id").GetString());
                    Assert.Equal(3, mcpRisk.GetProperty("revision").GetInt64());
                    Assert.Equal($"Risk {scope.Label} after worker restart",
                        mcpRisk.GetProperty("content").GetProperty("title").GetString());

                    await WaitForHttpAsync(owner.ForTenant(scope.TenantId), $"/v1/commitment-drafts/{scope.Commitments[0]}/revisions?program_id={scope.ProgramId}&minimum_draft_revision=3");
                    await WaitForHttpAsync(owner.ForTenant(scope.TenantId), $"/v1/risks/{scope.Risks[0]}/draft/revisions?program_id={scope.ProgramId}&minimum_risk_revision=3");
                    AssertReplayHistory((await ReadHttpAsync(owner.ForTenant(scope.TenantId), $"/v1/commitment-drafts/{scope.Commitments[0]}/revisions?program_id={scope.ProgramId}&minimum_draft_revision=3"))
                        .GetProperty("items").EnumerateArray().ToArray(), "draft_id",
                        scope.Commitments[0], "statement",
                        $"Commitment {scope.Label} after worker restart");
                    AssertReplayHistory((await ReadHttpAsync(owner.ForTenant(scope.TenantId), $"/v1/risks/{scope.Risks[0]}/draft/revisions?program_id={scope.ProgramId}&minimum_risk_revision=3"))
                        .GetProperty("items").EnumerateArray().ToArray(), "risk_id",
                        scope.Risks[0], "content.title",
                        $"Risk {scope.Label} after worker restart");

                    var mcpCommitmentHistory = await ReadToolAsync(mcp,
                        "bdgrz.commitment.draft.revision.list", new Dictionary<string, object?>
                        {
                            ["tenant_id"] = scope.TenantId,
                            ["program_id"] = scope.ProgramId,
                            ["draft_id"] = scope.Commitments[0],
                            ["minimum_draft_revision"] = 3,
                        });
                    var mcpRiskHistory = await ReadToolAsync(mcp,
                        "bdgrz.risk.draft.revisions.list", new Dictionary<string, object?>
                        {
                            ["tenant_id"] = scope.TenantId,
                            ["program_id"] = scope.ProgramId,
                            ["risk_id"] = scope.Risks[0],
                            ["minimum_risk_revision"] = 3,
                        });
                    AssertReplayHistory(mcpCommitmentHistory.GetProperty("items")
                        .EnumerateArray().ToArray(), "draft_id", scope.Commitments[0],
                        "statement", $"Commitment {scope.Label} after worker restart");
                    AssertReplayHistory(mcpRiskHistory.GetProperty("items")
                        .EnumerateArray().ToArray(), "risk_id", scope.Risks[0],
                        "content.title", $"Risk {scope.Label} after worker restart");
                }
            }
        }
        finally
        {
            await worker.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            worker.Dispose();
        }
    }

    static async Task<Seed> SeedAsync(HttpClient owner, string label)
    {
        using var tenantResponse = await owner.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
        {
            name = $"Draft read tenant {label}",
            slug = $"draft-read-{Guid.NewGuid():N}"[..24],
        });
        Assert.Equal(HttpStatusCode.Created, tenantResponse.StatusCode);
        var tenantId = Guid.Parse((await ReadAsync(tenantResponse))
            .GetProperty("tenant_id").GetString()!);
        var programId = await CreateProgramAsync(owner, tenantId);
        using var serviceResponse = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/client-services/{Uuid.CreateVersion4()}", new
        {
            program_id = programId,
            name = $"Client service {label}",
            purpose = "Provide the contracted service",
            owner_reference = "Operations",
        });
        Assert.Equal(HttpStatusCode.OK, serviceResponse.StatusCode);
        var serviceId = Guid.Parse((await ReadAsync(serviceResponse))
            .GetProperty("service_id").GetString()!);

        var controls = new Guid[2];
        var commitments = new Guid[2];
        var risks = new Guid[2];
        for (var index = 0; index < 2; index++)
        {
            using var control = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/AC-{label}-{index}", new
            {
                program_id = programId,
                content = ControlContent($"Access review {label} {index}"),
            });
            Assert.Equal(HttpStatusCode.OK, control.StatusCode);
            controls[index] = Guid.Parse((await ReadAsync(control))
                .GetProperty("control_id").GetString()!);

            using var commitment = await CommitmentHttpRequests.CreateAsync(owner, $"{tenantId}", $"{programId}",
                new
                {
                    service_id = serviceId,
                    kind = "service_commitment",
                    identifier = $"SC-{label}-{index}",
                    statement = $"Service promise {label} {index}",
                    context = "Draft",
                    source_reference = "Contract section 4",
                });
            Assert.Equal(HttpStatusCode.OK, commitment.StatusCode);
            commitments[index] = Guid.Parse((await ReadAsync(commitment))
                .GetProperty("draft_id").GetString()!);

            using var risk = await RiskDraftHttpRequests.CreateAsync(owner, $"{tenantId}", $"{programId}", new
            {
                identifier = $"R-{label}-{index}",
                title = $"Provider risk {label} {index}",
                scenario = "Provider becomes unavailable",
                potential_effect = "Service requests cannot be processed",
                source_note = "Management observation",
            });
            Assert.Equal(HttpStatusCode.OK, risk.StatusCode);
            risks[index] = Guid.Parse((await ReadAsync(risk))
                .GetProperty("risk_id").GetString()!);
        }

        using (var control = await owner.ForTenant(tenantId).PutAsJsonAsync(
                   $"/v1/controls/{controls[0]}/draft", new
                   {
                       command_id = Guid.NewGuid(),
                       program_id = programId,
                       expected_revision = 1,
                       content = ControlContent($"Revised access review {label}"),
                   }))
            Assert.Equal(HttpStatusCode.OK, control.StatusCode);
        using (var commitment = await CommitmentHttpRequests.ReviseAsync(owner, $"{tenantId}", $"{programId}",
                   $"{commitments[0]}", new
                   {
                       expected_revision = 1,
                       statement = $"Revised service promise {label}",
                       context = "Still draft",
                       source_reference = "Contract section 5",
                   }))
            Assert.Equal(HttpStatusCode.OK, commitment.StatusCode);
        using (var risk = await RiskDraftHttpRequests.ReviseAsync(owner, $"{tenantId}", $"{programId}", $"{risks[0]}", new
        {
            expected_revision = 1,
            title = $"Revised provider risk {label}",
            scenario = "Provider becomes unavailable",
            potential_effect = "Service requests cannot be processed",
            source_note = "Management observation",
        }))
            Assert.Equal(HttpStatusCode.OK, risk.StatusCode);

        var seed = new Seed(label, tenantId, programId, controls, commitments, risks);
        foreach (var spec in ExactSpecs(seed).Where(spec => spec.Revision == 2))
            await WaitForHttpAsync(owner.ForTenant(tenantId), spec.Path + "&minimum_revision=2");
        foreach (var spec in ListSpecs(seed).Where(spec => spec.ParentId is not null))
        {
            var minimum = spec.Tool switch
            {
                "bdgrz.control.draft.revisions.list" => "minimum_control_draft_revision",
                "bdgrz.commitment.draft.revision.list" => "minimum_draft_revision",
                _ => "minimum_risk_revision",
            };
            await WaitForHttpAsync(owner.ForTenant(tenantId), spec.Path + "&" + minimum + "=2");
        }
        foreach (var spec in ListSpecs(seed).Where(spec => spec.ParentId is null))
            await WaitForListAsync(owner, spec);
        return seed;
    }

    static async Task<ControlReplayScope> SeedControlAsync(HttpClient owner, string label)
    {
        using var tenant = await owner.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
        {
            name = $"Control replay tenant {label}",
            slug = $"control-replay-{Guid.NewGuid():N}"[..24],
        });
        Assert.Equal(HttpStatusCode.Created, tenant.StatusCode);
        var tenantId = Guid.Parse((await ReadAsync(tenant)).GetProperty("tenant_id").GetString()!);
        var programId = await CreateProgramAsync(owner, tenantId);
        using var created = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/CR-{label}-01", new
        {
            program_id = programId,
            content = ControlContent($"Control {label} initial"),
        });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var controlId = Guid.Parse((await ReadAsync(created)).GetProperty("control_id").GetString()!);
        var draftPath = $"/v1/controls/{controlId}/draft";
        using var revised = await owner.ForTenant(tenantId).PutAsJsonAsync(draftPath, new
        {
            command_id = Guid.NewGuid(),
            program_id = programId,
            expected_revision = 1,
            content = ControlContent($"Control {label} before worker restart"),
        });
        Assert.Equal(HttpStatusCode.OK, revised.StatusCode);
        await WaitForHttpAsync(owner.ForTenant(tenantId), $"/v1/controls/{controlId}/draft?program_id={programId}&minimum_revision=2");
        return new ControlReplayScope(label, tenantId, programId, controlId, draftPath);
    }

    static void AssertControlReplayHistory(JsonElement[] rows, ControlReplayScope scope)
    {
        Assert.Equal([1L, 2L, 3L], rows.Select(row =>
            row.GetProperty("revision").GetInt64()).Order());
        Assert.All(rows, row => Assert.Equal(scope.ControlId.ToString(),
            row.GetProperty("control_id").GetString()));
        var third = Assert.Single(rows, row => row.GetProperty("revision").GetInt64() == 3);
        Assert.Equal($"Control {scope.Label} after worker restart",
            third.GetProperty("content").GetProperty("title").GetString());
    }

    static void AssertReplayHistory(JsonElement[] rows, string idKey, Guid recordId,
        string contentKey, string expectedContent)
    {
        Assert.Equal([1L, 2L, 3L], rows.Select(row =>
            row.GetProperty("revision").GetInt64()).Order());
        Assert.All(rows, row => Assert.Equal(recordId.ToString(),
            row.GetProperty(idKey).GetString()));
        var third = Assert.Single(rows, row => row.GetProperty("revision").GetInt64() == 3);
        var content = third;
        foreach (var property in contentKey.Split('.'))
            content = content.GetProperty(property);
        Assert.Equal(expectedContent, content.GetString());
    }

    static ListSpec[] ListSpecs(Seed seed)
    {
        var program = $"program_id={seed.ProgramId}";
        Dictionary<string, object?> Input() => new()
        {
            ["tenant_id"] = seed.TenantId,
            ["program_id"] = seed.ProgramId,
        };
        Dictionary<string, object?> History(string field, Guid value)
        {
            var input = Input();
            input[field] = value;
            return input;
        }
        return
        [
            new("/v1/controls?" + program, "bdgrz.control.draft.list", Input(),
                "control_id", seed.Controls.Select(id => id.ToString()).ToArray(), seed),
            new("/v1/commitment-drafts?" + program, "bdgrz.commitment.draft.list", Input(),
                "draft_id", seed.Commitments.Select(id => id.ToString()).ToArray(), seed),
            new("/v1/risks?" + program, "bdgrz.risk.draft.list", Input(),
                "risk_id", seed.Risks.Select(id => id.ToString()).ToArray(), seed),
            new($"/v1/controls/{seed.Controls[0]}/draft-revisions?{program}",
                "bdgrz.control.draft.revisions.list",
                History("control_id", seed.Controls[0]), "revision", ["1", "2"], seed,
                seed.Controls[0], "control_id"),
            new($"/v1/commitment-drafts/{seed.Commitments[0]}/revisions?{program}",
                "bdgrz.commitment.draft.revision.list",
                History("draft_id", seed.Commitments[0]), "revision", ["1", "2"], seed,
                seed.Commitments[0], "draft_id"),
            new($"/v1/risks/{seed.Risks[0]}/draft/revisions?{program}",
                "bdgrz.risk.draft.revisions.list",
                History("risk_id", seed.Risks[0]), "revision", ["1", "2"], seed,
                seed.Risks[0], "risk_id"),
        ];
    }

    static ExactSpec[] ExactSpecs(Seed seed)
    {
        var program = $"program_id={seed.ProgramId}";
        Dictionary<string, object?> Input(string field, Guid value, long? revision = null)
        {
            var input = new Dictionary<string, object?>
            {
                ["tenant_id"] = seed.TenantId,
                ["program_id"] = seed.ProgramId,
                [field] = value,
            };
            if (revision is not null)
                input["revision"] = revision;
            return input;
        }
        return
        [
            new($"/v1/controls/{seed.Controls[0]}/draft?{program}",
                "bdgrz.control.draft.get", Input("control_id", seed.Controls[0]),
                seed, seed.Controls[0], "control_id", 2),
            new($"/v1/commitment-drafts/{seed.Commitments[0]}?{program}",
                "bdgrz.commitment.draft.get", Input("draft_id", seed.Commitments[0]),
                seed, seed.Commitments[0], "draft_id", 2),
            new($"/v1/risks/{seed.Risks[0]}/draft?{program}",
                "bdgrz.risk.draft.get", Input("risk_id", seed.Risks[0]),
                seed, seed.Risks[0], "risk_id", 2),
            new($"/v1/control-draft-revision?{program}&control_id={seed.Controls[0]}&revision=1",
                "bdgrz.control.draft.revision.get",
                Input("control_id", seed.Controls[0], 1),
                seed, seed.Controls[0], "control_id", 1),
            new($"/v1/commitment-draft-revision?{program}&draft_id={seed.Commitments[0]}&revision=1",
                "bdgrz.commitment.draft.revision.get",
                Input("draft_id", seed.Commitments[0], 1),
                seed, seed.Commitments[0], "draft_id", 1),
            new($"/v1/risk-draft-revision?{program}&risk_id={seed.Risks[0]}&revision=1",
                "bdgrz.risk.draft.revision.get",
                Input("risk_id", seed.Risks[0], 1),
                seed, seed.Risks[0], "risk_id", 1),
        ];
    }

    static IEnumerable<Probe> DenialProbes(Seed first, Seed second)
    {
        // A's record IDs beneath B's tenant and program.
        foreach (var spec in ExactSpecs(first))
        {
            var foreign = ExactSpecs(second).Single(other => other.Tool == spec.Tool);
            yield return new("record-swap " + spec.Tool, second.TenantId,
                foreign.Path.Replace(foreign.RecordId.ToString(), spec.RecordId.ToString(),
                    StringComparison.Ordinal),
                foreign.Tool,
                new Dictionary<string, object?>(foreign.Args)
                {
                    [foreign.RecordField] = spec.RecordId,
                });
        }
        foreach (var spec in ListSpecs(first).Where(item => item.ParentId is not null))
        {
            var foreign = ListSpecs(second).Single(other => other.Tool == spec.Tool);
            yield return new("record-swap " + spec.Tool, second.TenantId,
                foreign.Path.Replace(foreign.ParentId!.Value.ToString(),
                    spec.ParentId!.Value.ToString(), StringComparison.Ordinal),
                foreign.Tool,
                new Dictionary<string, object?>(foreign.Args)
                {
                    [foreign.ParentField!] = spec.ParentId,
                });
        }

        // B's tenant with A's program and record IDs; A's tenant with B's program.
        var specs = ListSpecs(first).Select(spec => (spec.Path, spec.Tool, spec.Args))
            .Concat(ExactSpecs(first).Select(spec => (spec.Path, spec.Tool, spec.Args)));
        foreach (var (path, tool, args) in specs)
        {
            yield return new("tenant-swap " + tool, second.TenantId, path, tool,
                new Dictionary<string, object?>(args) { ["tenant_id"] = second.TenantId });
            yield return new("program-swap " + tool, first.TenantId,
                path.Replace($"program_id={first.ProgramId}", $"program_id={second.ProgramId}",
                    StringComparison.Ordinal),
                tool,
                new Dictionary<string, object?>(args) { ["program_id"] = second.ProgramId });
        }
    }

    static async Task<ProbeResult> RunProbeAsync(HttpClient client, McpScenario mcp, Probe probe)
    {
        using var response = await client.ForTenant(probe.TenantId).GetAsync(probe.HttpPath);
        var httpBody = await response.Content.ReadAsStringAsync();
        var call = await mcp.When(probe.Tool, probe.Args);
        // Failures carry Portia's details in result metadata; successes carry structured content.
        var structured = Assert.IsType<JsonElement>(call.IsError ? call.Error : call.StructuredJson);
        return new(probe, response.StatusCode, httpBody, call.IsError,
            call.IsError ? structured.GetProperty("kind").GetString() : null,
            structured.GetRawText());
    }

    static async Task<ProbeResult> ProbeCursorTransplantAsync(HttpClient owner,
        McpScenario mcp, ListSpec from, ListSpec to)
    {
        var httpCursor = (await ReadHttpAsync(owner.ForTenant(from.Seed.TenantId), from.Path + "&limit=1")).NextCursor();
        Assert.False(string.IsNullOrWhiteSpace(httpCursor));
        var fromArgs = new Dictionary<string, object?>(from.Args) { ["limit"] = 1 };
        var mcpCursor = (await ReadToolAsync(mcp, from.Tool, fromArgs)).NextCursor();
        Assert.False(string.IsNullOrWhiteSpace(mcpCursor));
        return await RunProbeAsync(owner, mcp, new("cursor-transplant " + from.Tool, to.Seed.TenantId,
            to.Path + "&limit=1&cursor=" + Uri.EscapeDataString(httpCursor),
            to.Tool,
            new Dictionary<string, object?>(to.Args) { ["limit"] = 1, ["cursor"] = mcpCursor }));
    }

    static void AssertDenied(ProbeResult result, HttpStatusCode status, string kind)
    {
        Assert.True(result.HttpStatus == status,
            $"{result.Probe.Name} HTTP {result.Probe.HttpPath} returned " +
            $"{(int)result.HttpStatus}: {result.HttpBody}");
        Assert.True(result.McpIsError && result.McpKind == kind,
            $"{result.Probe.Name} MCP {result.Probe.Tool} returned {result.McpBody}");
    }

    static async Task<ListWalk> WalkHttpPagesAsync(HttpClient owner, ListSpec spec)
    {
        var pages = new List<JsonElement>();
        string? cursor = null;
        do
        {
            Assert.True(pages.Count < 20, $"HTTP cursor did not terminate: {spec.Tool}");
            var path = spec.Path + "&limit=1" +
                (cursor is null ? string.Empty : "&cursor=" + Uri.EscapeDataString(cursor));
            var page = await ReadHttpAsync(owner.ForTenant(spec.Seed.TenantId), path);
            pages.Add(page);
            cursor = page.NextCursor();
        } while (cursor is not null);
        return new(spec, "HTTP", pages);
    }

    static async Task<ListWalk> WalkMcpPagesAsync(McpScenario mcp, ListSpec spec)
    {
        var pages = new List<JsonElement>();
        string? cursor = null;
        do
        {
            Assert.True(pages.Count < 20, $"MCP cursor did not terminate: {spec.Tool}");
            var args = new Dictionary<string, object?>(spec.Args) { ["limit"] = 1 };
            if (cursor is not null)
                args["cursor"] = cursor;
            var page = await ReadToolAsync(mcp, spec.Tool, args);
            pages.Add(page);
            cursor = page.NextCursor();
        } while (cursor is not null);
        return new(spec, "MCP", pages);
    }

    static void AssertWalk(ListWalk walk)
    {
        var spec = walk.Spec;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var page in walk.Pages)
            AssertPage(page, spec, seen);
        Assert.Equal(spec.ExpectedIds.Order(StringComparer.OrdinalIgnoreCase),
            seen.Order(StringComparer.OrdinalIgnoreCase));
    }

    static void AssertPage(JsonElement page, ListSpec spec, HashSet<string> seen)
    {
        foreach (var item in page.GetProperty("items").EnumerateArray())
        {
            Assert.Equal(spec.Seed.TenantId.ToString(), item.GetProperty("tenant_id").GetString());
            Assert.Equal(spec.Seed.ProgramId.ToString(), item.GetProperty("program_id").GetString());
            if (spec.ParentId is { } parent)
                Assert.Equal(parent.ToString(), item.GetProperty(spec.ParentField!).GetString());
            var id = item.GetProperty(spec.IdField).ToString();
            Assert.Contains(id, spec.ExpectedIds, StringComparer.OrdinalIgnoreCase);
            Assert.True(seen.Add(id), $"Duplicate draft read row: {spec.Tool} {id}");
            AssertContentBelongsTo(item, spec.Seed);
        }
    }

    static void AssertExact(ExactRead read)
    {
        var (spec, view) = (read.Spec, read.View);
        Assert.Equal(spec.Seed.TenantId.ToString(), view.GetProperty("tenant_id").GetString());
        Assert.Equal(spec.Seed.ProgramId.ToString(), view.GetProperty("program_id").GetString());
        Assert.Equal(spec.RecordId.ToString(), view.GetProperty(spec.RecordField).GetString());
        Assert.Equal(spec.Revision, view.GetProperty("revision").GetInt64());
        AssertContentBelongsTo(view, spec.Seed);
    }

    static void AssertContentBelongsTo(JsonElement view, Seed seed)
    {
        Assert.Contains($"-{seed.Label}-", view.GetProperty("identifier").GetString(),
            StringComparison.Ordinal);
        var text = view.TryGetProperty("statement", out var statement)
            ? statement.GetString()
            : view.GetProperty("content").GetProperty("title").GetString();
        Assert.Contains($" {seed.Label}", text, StringComparison.Ordinal);
    }

    static async Task<JsonElement> ReadHttpAsync(TenantHttpClient client, string path)
    {
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }

    static async Task<JsonElement> ReadToolAsync(McpScenario mcp, string tool,
        Dictionary<string, object?> args)
    {
        var call = await mcp.When(tool, args).ExpectSuccess();
        return Assert.IsType<JsonElement>(call.StructuredJson).GetProperty("result");
    }

    static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    static async Task WaitForHttpAsync(TenantHttpClient client, string path)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync(path);
            if (response.StatusCode == HttpStatusCode.OK)
                return;
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            await Task.Delay(250);
        }
        throw new TimeoutException($"Draft projection did not catch up: {path}");
    }

    static async Task WaitForListAsync(HttpClient client, ListSpec spec)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.ForTenant(spec.Seed.TenantId).GetAsync(spec.Path + "&limit=100");
            if (response.StatusCode == HttpStatusCode.OK)
            {
                var ids = (await ReadAsync(response)).GetProperty("items").EnumerateArray()
                    .Select(item => item.GetProperty(spec.IdField).ToString())
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                if (spec.ExpectedIds.All(ids.Contains))
                    return;
            }
            else
                Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            await Task.Delay(250);
        }
        throw new TimeoutException($"Draft list did not include every seeded record: {spec.Path}");
    }

    static async Task<Guid> CreateProgramAsync(HttpClient owner, Guid tenantId)
    {
        await TeamAuthorityE2ESupport.WaitForFounderAdministrationAsync(owner, tenantId);
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/programs/{Uuid.CreateVersion4()}", new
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
            if (response.StatusCode == HttpStatusCode.OK)
                return Guid.Parse((await ReadAsync(response)).GetProperty("program_id").GetString()!);
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                await response.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }
        throw new TimeoutException("Program creation never became authorized.");
    }

    static object ControlContent(string title) => new
    {
        title,
        objective = "Ensure access is reviewed",
        description = "People with privileged access are reviewed.",
        implementation_narrative = "The security lead reviews the access listing.",
        expected_evidence_descriptions = new[] { "Review record", "Access listing" },
    };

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

    sealed record Seed(string Label, Guid TenantId, Guid ProgramId, Guid[] Controls,
        Guid[] Commitments, Guid[] Risks);

    sealed record ControlReplayScope(string Label, Guid TenantId, Guid ProgramId,
        Guid ControlId, string DraftPath);

    sealed record ListSpec(string Path, string Tool, Dictionary<string, object?> Args,
        string IdField, string[] ExpectedIds, Seed Seed, Guid? ParentId = null,
        string? ParentField = null)
    {
        public Probe AsProbe(string name) => new($"{name} {Tool}", Seed.TenantId, Path, Tool, Args);
    }

    sealed record ExactSpec(string Path, string Tool, Dictionary<string, object?> Args,
        Seed Seed, Guid RecordId, string RecordField, long Revision)
    {
        public Probe AsProbe(string name) => new($"{name} {Tool}", Seed.TenantId, Path, Tool, Args);
    }

    sealed record ListWalk(ListSpec Spec, string Transport, List<JsonElement> Pages);

    sealed record ExactRead(ExactSpec Spec, string Transport, JsonElement View);

    sealed record Probe(string Name, Guid TenantId, string HttpPath, string Tool,
        Dictionary<string, object?> Args);

    sealed record ProbeResult(Probe Probe, HttpStatusCode HttpStatus, string HttpBody,
        bool McpIsError, string? McpKind, string McpBody);
}
