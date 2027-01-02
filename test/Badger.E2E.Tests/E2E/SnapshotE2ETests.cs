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
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Services;
using Badger.Features.UserIdentities.Services;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class SnapshotE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    static readonly string[] SecurityCategory = ["security"];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldFreezeExactScopeGivenStandaloneOrSplitWorker(bool splitWorker)
    {
        // Arrange
        var applicationName = $"compliance-snapshot-{Guid.NewGuid():N}";
        IHost? worker = null;
        IHost? replayWorker = null;
        if (splitWorker)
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
                TestHostMode.Set(splitWorker ? "api" : "in-process");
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
                    $"snapshot-owner-{Guid.NewGuid():N}@example.com");
                await TenantInvitationTestSupport.LoginAsync(outsider,
                    $"snapshot-outsider-{Guid.NewGuid():N}@example.com");
                using var createdTenant = await owner.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
                {
                    name = "Snapshot E2E",
                    slug = $"snapshot-{Guid.NewGuid():N}"[..24],
                }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.Created, createdTenant.StatusCode);
                var tenant = await ReadAsync(createdTenant);
                var tenantId = tenant.GetProperty("tenant_id").GetString()!;
                var plan = new
                {
                    target_readiness_date = "2027-01-31",
                    target_type_i_as_of_date = "2027-03-31",
                    target_type_ii_start_date = "2027-04-01",
                    target_type_ii_end_date = "2028-03-31",
                    readiness_advisor = "Advisor A",
                    audit_firm = (string?)null,
                };
                var programId = await CreateProgramAsync(owner, tenantId, plan);
                _ = await WaitForAsync(owner.ForTenant(tenantId), $"/v1/programs/{programId}",
                    static view => view.GetProperty("revision").GetInt64() == 1);

                using var createdBoundary = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/programs/{programId}/boundary", new
                {
                    content = new
                    {
                        statement = "The first client service is in scope.",
                        engagement_stage = "readiness",
                        trust_services_categories = SecurityCategory,
                        entries = new[]
                        {
                            new
                            {
                                entry_id = Uuid.CreateVersion4(),
                                kind = "inclusion",
                                subject_type = "service",
                                subject = "Client service",
                                governed_record_id = (string?)null,
                                owner_reference = "Compliance lead",
                                rationale = "Ownership is being confirmed.",
                                unresolved = true,
                            },
                        },
                    },
                }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, createdBoundary.StatusCode);
                var boundary = await ReadAsync(createdBoundary);
                var boundaryId = boundary.GetProperty("boundary_id").GetString()!;
                var versionId = boundary.GetProperty("draft_version_id").GetString()!;
                _ = await WaitForAsync(owner.ForTenant(tenantId), $"/v1/boundaries/{boundaryId}",
                    static view => view.GetProperty("draft").ValueKind == JsonValueKind.Object);

                var freezeBody = new
                {
                    program_id = programId,
                    expected_program_revision = 1,
                    boundary_id = boundaryId,
                    approved_boundary_version_id = versionId,
                };
                using var incomplete = await owner.ForTenant(tenantId).PostAsJsonAsync("/v1/scope-snapshots", freezeBody, Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.NotFound, incomplete.StatusCode);
                using var beforeFreeze = await owner.ForTenant(tenantId).GetAsync(
                    $"/v1/scope-snapshots?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, beforeFreeze.StatusCode);
                var emptyHistory = await ReadAsync(beforeFreeze);
                Assert.Empty(emptyHistory.GetProperty("items").EnumerateArray());

                using var previewResponse = await owner.ForTenant(tenantId).GetAsync(
                    $"/v1/boundary-versions/{versionId}/impact?boundary_id={boundaryId}&expected_revision=1", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, previewResponse.StatusCode);
                var preview = await ReadAsync(previewResponse);
                Assert.True(preview.GetProperty("complete").GetBoolean());
                var digest = preview.GetProperty("digest").GetString()!;

                var reviewerEmail = $"snapshot-reviewer-{Guid.NewGuid():N}@example.com";
                var invitationId = Uuid.CreateVersion4();
                using var invitation = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/invitations/{invitationId}", new { email_address = reviewerEmail, affiliation = "client_personnel", administrator = false }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, invitation.StatusCode);
                var delivery = splitWorker
                    ? worker!.Services.GetRequiredService<MockTenantInvitationDelivery>()
                    : factory.Services.GetRequiredService<MockTenantInvitationDelivery>();
                string? token = null;
                var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
                while (DateTimeOffset.UtcNow < deadline &&
                       !delivery.TryGetLatest(Uuid.Parse(tenantId, CultureInfo.InvariantCulture),
                           reviewerEmail, out token))
                    await Task.Delay(250, TestContext.Current.CancellationToken);
                Assert.NotNull(token);
                using var reviewer = factory.CreateClient();
                var reviewerId = await TenantInvitationTestSupport.LoginAsync(reviewer,
                    reviewerEmail);
                await TenantInvitationTestSupport.VerifyEmailAsync(factory, reviewer,
                    reviewerId, reviewerEmail,
                    splitWorker ? worker!.Services.GetRequiredService<MockEmailChallengeDelivery>() : null);
                using var accepted = await reviewer.ForTenant(tenantId).PutAsJsonAsync($"/v1/invitations/{invitationId}/acceptance", new { email_address = reviewerEmail, token }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
                var parsedTenantId = Uuid.Parse(tenantId, CultureInfo.InvariantCulture);
                var reviewerMemberId = RbacIds.Member(parsedTenantId,
                    Uuid.Parse(reviewerId, CultureInfo.InvariantCulture));
                using var assigned = await MembershipRequests.AssignTeamMemberAsync(
                    splitWorker ? worker!.Services : factory.Services, owner, parsedTenantId,
                    BuiltInRbac.PowerUsersTeamId(parsedTenantId), reviewerMemberId);
                Assert.Equal(HttpStatusCode.OK, assigned.StatusCode);
                await TeamAuthorityE2ESupport.WaitForPowerUsersTeamRoleAsync(owner,
                    parsedTenantId);

                await PutUntilOkAsync(reviewer.ForTenant(tenantId), $"/v1/boundaries/{boundaryId}/drafts/{versionId}/reviews/{Guid.NewGuid()}", new
                {
                    expected_revision = 1,
                    outcome = "accept",
                    rationale = "The initial scope is understood.",
                });
                var reviewed = await WaitForAsync(owner.ForTenant(tenantId), $"/v1/boundaries/{boundaryId}",
                    static view => view.GetProperty("latest_decision").ValueKind ==
                                   JsonValueKind.Object);
                var decisionId = reviewed.GetProperty("latest_decision")
                    .GetProperty("decision_id").GetString()!;
                using var approved = await reviewer.ForTenant(tenantId).PutAsJsonAsync($"/v1/boundaries/{boundaryId}/drafts/{versionId}/approvals/{Guid.NewGuid()}", new
                {
                    expected_revision = 1,
                    accepted_review_decision_id = decisionId,
                    effective_from = "2027-01-01",
                    rationale = "Approved for scoped planning.",
                    impact_digest = digest,
                }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
                _ = await WaitForAsync(owner.ForTenant(tenantId), $"/v1/boundary-versions/{versionId}?boundary_id={boundaryId}",
                    static view => view.GetProperty("status").GetString() == "approved");

                // Act
                if (splitWorker)
                {
                    await worker!.StopAsync(TestContext.Current.CancellationToken);
                    worker.Dispose();
                    worker = null;
                }
                using var frozenResponse = await owner.ForTenant(tenantId).PostAsJsonAsync("/v1/scope-snapshots", freezeBody, Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, frozenResponse.StatusCode);
                var frozen = await ReadAsync(frozenResponse);
                var snapshotId = frozen.GetProperty("snapshot_id").GetString()!;
                var originalDigest = frozen.GetProperty("content_sha256").GetString()!;
                if (splitWorker)
                {
                    using var lagged = await owner.ForTenant(tenantId).GetAsync($"/v1/scope-snapshots/{snapshotId}?minimum_revision=1", Xunit.TestContext.Current.CancellationToken);
                    Assert.Equal(HttpStatusCode.Conflict, lagged.StatusCode);
                    using var sourceOnly = await owner.ForTenant(tenantId).GetAsync($"/v1/scope-snapshots/{snapshotId}/manifest-regeneration", Xunit.TestContext.Current.CancellationToken);
                    Assert.Equal(HttpStatusCode.OK, sourceOnly.StatusCode);
                    Assert.Equal(originalDigest,
                        (await ReadAsync(sourceOnly)).GetProperty("content_sha256").GetString());
                    await using var sourceOnlyMcp = await McpScenario.ConnectAsync(owner,
                        new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);
                    _ = await sourceOnlyMcp.When(
                        "bdgrz.snapshot.program_scope.manifest_regenerate",
                        new Dictionary<string, object?>
                        {
                            ["tenant_id"] = tenantId,
                            ["snapshot_id"] = snapshotId,
                        }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
                    replayWorker = BuildWorker(applicationName);
                    await replayWorker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                }
                var original = await WaitForAsync(owner.ForTenant(tenantId),
                    $"/v1/scope-snapshots/{snapshotId}?minimum_revision=1",
                    static view => view.GetProperty("revision").GetInt64() == 1);
                var verification = await WaitForAsync(owner.ForTenant(tenantId), $"/v1/scope-snapshots/{snapshotId}/verification",
                    static view => view.GetProperty("verified").GetBoolean());
                using var regeneratedResponse = await owner.ForTenant(tenantId).GetAsync($"/v1/scope-snapshots/{snapshotId}/manifest-regeneration", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, regeneratedResponse.StatusCode);
                var regenerated = await ReadAsync(regeneratedResponse);

                // Assert
                Assert.Equal(64, originalDigest.Length);
                Assert.Equal("program_scope", original.GetProperty("kind").GetString());
                Assert.Equal(1, original.GetProperty("manifest")
                    .GetProperty("program_revision").GetInt64());
                Assert.Equal(originalDigest, original.GetProperty("content_sha256").GetString());
                Assert.Equal(original.GetProperty("canonical_manifest").GetString(),
                    regenerated.GetProperty("canonical_manifest").GetString());
                Assert.Equal(originalDigest,
                    regenerated.GetProperty("content_sha256").GetString());
                Assert.Equal("verified", verification.GetProperty("snapshot")
                    .GetProperty("status").GetString());
                Assert.Equal("verified", verification.GetProperty("program_revision")
                    .GetProperty("status").GetString());
                Assert.Equal("verified", verification.GetProperty("approved_boundary_version")
                    .GetProperty("status").GetString());
                using var listedResponse = await owner.ForTenant(tenantId).GetAsync(
                    $"/v1/scope-snapshots?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, listedResponse.StatusCode);
                var listed = await ReadAsync(listedResponse);
                Assert.Contains(listed.GetProperty("items").EnumerateArray(), item =>
                    item.GetProperty("snapshot_id").GetString() == snapshotId);
                using var deniedRead = await outsider.ForTenant(tenantId).GetAsync($"/v1/scope-snapshots/{snapshotId}", Xunit.TestContext.Current.CancellationToken);
                using var deniedVerification = await outsider.ForTenant(tenantId).GetAsync($"/v1/scope-snapshots/{snapshotId}/verification", Xunit.TestContext.Current.CancellationToken);
                using var deniedRegeneration = await outsider.ForTenant(tenantId).GetAsync($"/v1/scope-snapshots/{snapshotId}/manifest-regeneration", Xunit.TestContext.Current.CancellationToken);
                using var deniedList = await outsider.ForTenant(tenantId).GetAsync(
                    $"/v1/scope-snapshots?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
                using var deniedFreeze = await outsider.ForTenant(tenantId).PostAsJsonAsync("/v1/scope-snapshots", freezeBody, Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.NotFound, deniedRead.StatusCode);
                Assert.Equal(deniedRead.StatusCode, deniedVerification.StatusCode);
                Assert.Equal(deniedRead.StatusCode, deniedRegeneration.StatusCode);
                Assert.Equal(deniedRead.StatusCode, deniedList.StatusCode);
                Assert.Equal(deniedRead.StatusCode, deniedFreeze.StatusCode);
                using var secondTenantResponse = await owner.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
                {
                    name = "Second snapshot tenant",
                    slug = $"snapshot-other-{Guid.NewGuid():N}"[..24],
                }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.Created, secondTenantResponse.StatusCode);
                var secondTenant = await ReadAsync(secondTenantResponse);
                var secondTenantId = secondTenant.GetProperty("tenant_id").GetString()!;
                using var foreignRealm = await owner.ForTenant(secondTenantId).GetAsync($"/v1/scope-snapshots/{snapshotId}/verification", Xunit.TestContext.Current.CancellationToken);
                using var foreignRegeneration = await owner.ForTenant(secondTenantId).GetAsync($"/v1/scope-snapshots/{snapshotId}/manifest-regeneration", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.NotFound, foreignRealm.StatusCode);
                Assert.Equal(foreignRealm.StatusCode, foreignRegeneration.StatusCode);
                using var future = await owner.ForTenant(tenantId).GetAsync($"/v1/scope-snapshots/{snapshotId}?minimum_revision=2", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.Conflict, future.StatusCode);
                using var invalid = await owner.ForTenant(tenantId).GetAsync($"/v1/scope-snapshots/{snapshotId}?minimum_revision=0", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

                var input = new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantId,
                    ["snapshot_id"] = snapshotId,
                    ["minimum_revision"] = 1,
                };
                await using (var ownerMcp = await McpScenario.ConnectAsync(owner,
                                 new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
                {
                    _ = await ownerMcp.When("bdgrz.snapshot.get", input, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
                    _ = await ownerMcp.When("bdgrz.snapshot.program_scope.verify",
                        new Dictionary<string, object?>
                        {
                            ["tenant_id"] = tenantId,
                            ["snapshot_id"] = snapshotId,
                        }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
                    _ = await ownerMcp.When(
                        "bdgrz.snapshot.program_scope.manifest_regenerate",
                        new Dictionary<string, object?>
                        {
                            ["tenant_id"] = tenantId,
                            ["snapshot_id"] = snapshotId,
                        }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
                    _ = await ownerMcp.When(
                        "bdgrz.snapshot.program_scope.manifest_regenerate",
                        new Dictionary<string, object?>
                        {
                            ["tenant_id"] = secondTenantId,
                            ["snapshot_id"] = snapshotId,
                        }, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
                    _ = await ownerMcp.When("bdgrz.snapshot.program_scope.freeze",
                        new Dictionary<string, object?>
                        {
                            ["tenant_id"] = tenantId,
                            ["program_id"] = programId,
                            ["expected_program_revision"] = 1,
                            ["boundary_id"] = boundaryId,
                            ["approved_boundary_version_id"] = versionId,
                        }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
                }
                await using (var outsiderMcp = await McpScenario.ConnectAsync(outsider,
                                 new Uri(outsider.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
                {
                    _ = await outsiderMcp.When("bdgrz.snapshot.get", input, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
                    _ = await outsiderMcp.When("bdgrz.snapshot.program_scope.verify",
                        new Dictionary<string, object?>
                        {
                            ["tenant_id"] = tenantId,
                            ["snapshot_id"] = snapshotId,
                        }, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
                    _ = await outsiderMcp.When(
                        "bdgrz.snapshot.program_scope.manifest_regenerate",
                        new Dictionary<string, object?>
                        {
                            ["tenant_id"] = tenantId,
                            ["snapshot_id"] = snapshotId,
                        }, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
                    _ = await outsiderMcp.When("bdgrz.snapshot.program_scope.freeze",
                        new Dictionary<string, object?>
                        {
                            ["tenant_id"] = tenantId,
                            ["program_id"] = programId,
                            ["expected_program_revision"] = 1,
                            ["boundary_id"] = boundaryId,
                            ["approved_boundary_version_id"] = versionId,
                        }, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
                }

                using var revised = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/revisions/{Uuid.CreateVersion4()}", new
                {
                    program_id = programId,
                    expected_revision = 1,
                    name = "Revised program name",
                    plan,
                }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, revised.StatusCode);
                _ = await WaitForAsync(owner.ForTenant(tenantId), $"/v1/program-revision?program_id={programId}&revision=2",
                    static view => view.GetProperty("revision").GetInt64() == 2);
                using var amendedResponse = await owner.ForTenant(tenantId).PostAsJsonAsync($"/v1/scope-snapshots/{snapshotId}/amendments", new
                {
                    program_id = programId,
                    expected_program_revision = 2,
                    boundary_id = boundaryId,
                    approved_boundary_version_id = versionId,
                    reason = "Updated the program plan.",
                }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, amendedResponse.StatusCode);
                var amended = await ReadAsync(amendedResponse);
                var amendedId = amended.GetProperty("snapshot_id").GetString()!;
                var amendedView = await WaitForAsync(owner.ForTenant(tenantId), $"/v1/scope-snapshots/{amendedId}",
                    static view => view.GetProperty("revision").GetInt64() == 1);
                Assert.Equal(snapshotId, amendedView.GetProperty("root_snapshot_id").GetString());
                Assert.Equal(snapshotId, amendedView.GetProperty("amends_snapshot_id").GetString());
                Assert.NotEqual(originalDigest,
                    amendedView.GetProperty("content_sha256").GetString());
                var boundedPredecessorId = amendedId;
                var amendmentBody = new
                {
                    program_id = programId,
                    expected_program_revision = 2,
                    boundary_id = boundaryId,
                    approved_boundary_version_id = versionId,
                    reason = "A bounded correction.",
                };
                for (var amendmentNumber = 2; amendmentNumber <= 8; amendmentNumber++)
                {
                    using var boundedAmendment = await owner.ForTenant(tenantId).PostAsJsonAsync(
                        $"/v1/scope-snapshots/{boundedPredecessorId}/amendments", amendmentBody, Xunit.TestContext.Current.CancellationToken);
                    Assert.Equal(HttpStatusCode.OK, boundedAmendment.StatusCode);
                    boundedPredecessorId = (await ReadAsync(boundedAmendment))
                        .GetProperty("snapshot_id").GetString()!;
                }
                using var overLimit = await owner.ForTenant(tenantId).PostAsJsonAsync(
                    $"/v1/scope-snapshots/{boundedPredecessorId}/amendments", amendmentBody, Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.Conflict, overLimit.StatusCode);
                await using var boundedMcp = await McpScenario.ConnectAsync(owner,
                    new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);
                var concurrentHttp = owner.ForTenant(tenantId).GetAsync($"/v1/scope-snapshots/{boundedPredecessorId}/manifest-regeneration", Xunit.TestContext.Current.CancellationToken);
                var concurrentMcp = Task.Run(async () =>
                {
                    _ = await boundedMcp.When(
                        "bdgrz.snapshot.program_scope.manifest_regenerate",
                        new Dictionary<string, object?>
                        {
                            ["tenant_id"] = tenantId,
                            ["snapshot_id"] = boundedPredecessorId,
                        }).ExpectSuccess();
                }, Xunit.TestContext.Current.CancellationToken);
                await Task.WhenAll(concurrentHttp, concurrentMcp);
                using var boundedRegeneration = await concurrentHttp;
                Assert.Equal(HttpStatusCode.OK, boundedRegeneration.StatusCode);
                using var originalAgain = await owner.ForTenant(tenantId).GetAsync($"/v1/scope-snapshots/{snapshotId}", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, originalAgain.StatusCode);
                var unchanged = await ReadAsync(originalAgain);
                Assert.Equal(originalDigest, unchanged.GetProperty("content_sha256").GetString());
                using var regeneratedOriginal = await owner.ForTenant(tenantId).GetAsync($"/v1/scope-snapshots/{snapshotId}/manifest-regeneration", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, regeneratedOriginal.StatusCode);
                Assert.Equal(original.GetProperty("canonical_manifest").GetString(),
                    (await ReadAsync(regeneratedOriginal)).GetProperty("canonical_manifest")
                    .GetString());
                using var verifiedAfterAmendment = await owner.ForTenant(tenantId).GetAsync($"/v1/scope-snapshots/{snapshotId}/verification", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, verifiedAfterAmendment.StatusCode);
                Assert.True((await ReadAsync(verifiedAfterAmendment))
                    .GetProperty("verified").GetBoolean());
            }
        }
        finally
        {
            if (replayWorker is not null)
            {
                await replayWorker.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                replayWorker.Dispose();
            }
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

    static async Task<string> CreateProgramAsync(HttpClient owner, string tenantId, object plan)
    {
        await TeamAuthorityE2ESupport.WaitForFounderAdministrationAsync(owner, tenantId);
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/programs/{Uuid.CreateVersion4()}",
                new { name = "Snapshot program", plan });
            if (response.StatusCode == HttpStatusCode.OK)
            {
                var created = await ReadAsync(response);
                return created.GetProperty("program_id").GetString()!;
            }
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                await response.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }
        throw new InvalidOperationException("The program could not be created before the deadline.");
    }

    static async Task PutUntilOkAsync(TenantHttpClient client, string path, object body)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        string? lastResponse = null;
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.PutAsJsonAsync(path, body);
            if (response.StatusCode == HttpStatusCode.OK)
                return;
            lastResponse = $"{(int)response.StatusCode} " +
                await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound,
                lastResponse);
            await Task.Delay(250);
        }
        throw new TimeoutException($"The command for {path} did not succeed; last response: " +
            lastResponse);
    }

    static async Task<JsonElement> WaitForAsync(TenantHttpClient client, string path,
        Func<JsonElement, bool> predicate)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync(path);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                var view = await ReadAsync(response);
                if (predicate(view))
                    return view;
            }
            else
                Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Conflict,
                    await response.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }
        throw new InvalidOperationException("The projection did not catch up before the deadline.");
    }

    static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();
}
