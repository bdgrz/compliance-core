using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Badger;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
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
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.Programs.Aggregates;
using Badger.Features.Programs.Events;
using Badger.Features.SourceUse.Handlers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.Work.Commands;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class ProgramE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    static readonly string[] SecurityCategory = ["security"];

    [Fact]
    public async Task ShouldProjectProgramChangesGivenIndependentWorker()
    {
        // Arrange
        var applicationName = $"compliance-program-split-{Guid.NewGuid():N}";
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = "Development",
        });
        builder.Configuration["Fitz:Endpoint"] = broker.WebSocketEndpoint;
        builder.Configuration["Fitz:ApplicationName"] = applicationName;
        builder.Configuration["Fitz:StartupTimeoutSeconds"] = "30";
        builder.Services.AddCompliance(builder.Configuration, developerAuthentication: true).AddWorkers();
        using var worker = builder.Build();

        // Act
        await worker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);

        // Assert
        try
        {
            await using var factory = E2EAppFactory.Create(broker, applicationName);
            var priorMode = TestHostMode.Current;
            HttpClient owner;
            try
            {
                TestHostMode.Set("api");
                owner = factory.CreateClient();
            }
            finally
            {
                TestHostMode.Set(priorMode);
            }
            using (owner)
            {
                var ownerEmail = $"program-split-owner-{Guid.NewGuid():N}@example.com";
                var ownerUserId = await TenantInvitationTestSupport.LoginAsync(owner, ownerEmail);
                using var tenantResponse = await owner.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
                {
                    name = "Split Program",
                    slug = $"split-program-{Guid.NewGuid():N}"[..24],
                }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.Created, tenantResponse.StatusCode);
                var tenant = await tenantResponse.Content.ReadFromJsonAsync<TenantRegistrationDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                Assert.NotNull(tenant);
                await TeamAuthorityE2ESupport.WaitForFounderAdministrationAsync(owner, tenant.TenantId);
                var plan = new
                {
                    target_readiness_date = "2027-01-31",
                    target_type_i_as_of_date = "2027-03-31",
                    target_type_ii_start_date = "2027-04-01",
                    target_type_ii_end_date = "2028-03-31",
                    readiness_advisor = "Advisor A",
                    audit_firm = (string?)null,
                };
                ProgramRegistrationDocument? registration = null;
                var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
                while (DateTimeOffset.UtcNow < deadline)
                {
                    using var response = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/programs/{Uuid.CreateVersion4()}", new { name = "Split program", plan }, cancellationToken: TestContext.Current.CancellationToken);
                    if (response.StatusCode == HttpStatusCode.OK)
                    {
                        registration = await response.Content.ReadFromJsonAsync<ProgramRegistrationDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                        break;
                    }
                    Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                        await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
                    await Task.Delay(250, TestContext.Current.CancellationToken);
                }
                Assert.NotNull(registration);
                ProgramDocument? projected = null;
                while (DateTimeOffset.UtcNow < deadline)
                {
                    using var response = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/programs/{registration.ProgramId}", Xunit.TestContext.Current.CancellationToken);
                    if (response.StatusCode == HttpStatusCode.OK)
                    {
                        projected = await response.Content.ReadFromJsonAsync<ProgramDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                        if (projected?.Revision == 1)
                            break;
                    }
                    await Task.Delay(250, TestContext.Current.CancellationToken);
                }
                Assert.Equal("Split program", projected?.Name);
                var tenantId = Uuid.Parse(tenant.TenantId, CultureInfo.InvariantCulture);
                var programId = Uuid.Parse(registration.ProgramId, CultureInfo.InvariantCulture);
                ProgramCreated? storedProgram = null;
                await foreach (var record in worker.Services.GetRequiredService<IEventStore>()
                                   .ReadAsync(new ComplianceProgram(tenantId, programId).Stream, 0,
                                       CancellationToken.None))
                {
                    storedProgram = Assert.IsType<ProgramCreated>(record.Event);
                }
                Assert.Equal(ActorReference.ForMember(RbacIds.Member(tenantId,
                        Uuid.Parse(ownerUserId, CultureInfo.InvariantCulture)),
                    ownerEmail), storedProgram?.Operation.Actor);
                var administratorsTeamId = BuiltInRbac.AdministratorsTeamId(tenantId);
                ActorReference? bootstrapActor = null;
                await foreach (var record in worker.Services.GetRequiredService<IEventStore>()
                                   .ReadAsync(new Team(tenantId, administratorsTeamId).Stream, 0,
                                       CancellationToken.None))
                {
                    if (record.Event is TeamDefined)
                        bootstrapActor = ActorReference.FromSystemMetadata(record.Event.Metadata);
                }
                Assert.Equal(ActorReference.ForSystemProcess("reactor:TenantRbacBootstrap",
                    "TenantRbacBootstrap"), bootstrapActor);
                using var actorResponse = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/programs/{registration.ProgramId}", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, actorResponse.StatusCode);
                using var actorDocument = JsonDocument.Parse(
                    await actorResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
                var actorView = actorDocument.RootElement.GetProperty("last_changed_by");
                Assert.Equal("member", actorView.GetProperty("kind").GetString());
                Assert.Equal(ownerEmail, actorView.GetProperty("display").GetString());
                await using (var actorMcp = await McpScenario.ConnectAsync(owner,
                                 new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
                {
                    var toolResult = await actorMcp.When("bdgrz.program.get",
                        new Dictionary<string, object?>
                        {
                            ["tenant_id"] = tenant.TenantId,
                            ["program_id"] = registration.ProgramId,
                        }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
                    var toolView = Assert.IsType<JsonElement>(toolResult.StructuredJson)
                        .GetProperty("result").GetProperty("last_changed_by");
                    Assert.Equal("member", toolView.GetProperty("kind").GetString());
                    Assert.Equal(ownerEmail, toolView.GetProperty("display").GetString());
                }
                using var pendingSplitRevision = await owner.ForTenant(tenant.TenantId).GetAsync(
                    $"/v1/programs/{registration.ProgramId}?minimum_revision=2", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.Conflict, pendingSplitRevision.StatusCode);
                using var initialSetupResponse = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/setup-work?program_id={registration.ProgramId}", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, initialSetupResponse.StatusCode);
                var initialSetup = await initialSetupResponse.Content
                    .ReadFromJsonAsync<ProgramSetupDocument>(cancellationToken: TestContext.Current.CancellationToken);
                Assert.Contains(initialSetup?.Items ?? [], item => item.Code == "define_system_boundary");
                using var revised = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/revisions/{Uuid.CreateVersion4()}", new { program_id = registration.ProgramId, expected_revision = 1, name = "Split program revised", plan }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, revised.StatusCode);
                while (DateTimeOffset.UtcNow < deadline)
                {
                    using var response = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/programs/{registration.ProgramId}", Xunit.TestContext.Current.CancellationToken);
                    projected = await response.Content.ReadFromJsonAsync<ProgramDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                    if (projected?.Revision == 2)
                        break;
                    await Task.Delay(250, TestContext.Current.CancellationToken);
                }
                Assert.Equal("Split program revised", projected?.Name);
                Assert.Equal(2, projected?.Revision);
                using var splitExactRevision = await owner.ForTenant(tenant.TenantId).GetAsync(
                    $"/v1/program-revision?program_id={registration.ProgramId}&revision=2", Xunit.TestContext.Current.CancellationToken);
                using var splitHistoryAnchor = await owner.ForTenant(tenant.TenantId).GetAsync(
                    $"/v1/revisions?program_id={registration.ProgramId}&minimum_program_revision=2", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, splitExactRevision.StatusCode);
                Assert.Equal(HttpStatusCode.OK, splitHistoryAnchor.StatusCode);
                using var revisionDocument = JsonDocument.Parse(
                    await splitExactRevision.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
                Assert.Equal("member", revisionDocument.RootElement.GetProperty("actor")
                    .GetProperty("kind").GetString());
                using var currentSplitRevision = await owner.ForTenant(tenant.TenantId).GetAsync(
                    $"/v1/programs/{registration.ProgramId}?minimum_revision=2", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, currentSplitRevision.StatusCode);
                using var currentSetupRevision = await owner.ForTenant(tenant.TenantId).GetAsync(
                    $"/v1/setup-work?program_id={registration.ProgramId}&minimum_program_revision=2", Xunit.TestContext.Current.CancellationToken);
                using var futureSetupRevision = await owner.ForTenant(tenant.TenantId).GetAsync(
                    $"/v1/setup-work?program_id={registration.ProgramId}&minimum_program_revision=3", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, currentSetupRevision.StatusCode);
                Assert.Equal(HttpStatusCode.Conflict, futureSetupRevision.StatusCode);

                using var serviceCreated = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/client-services/{Uuid.CreateVersion4()}", new
                {
                    program_id = registration.ProgramId,
                    name = "Service A",
                    purpose = "Handle customer requests",
                    owner_reference = "Operations",
                }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, serviceCreated.StatusCode);
                var service = await serviceCreated.Content
                    .ReadFromJsonAsync<ClientServiceRegistrationDocument>(cancellationToken: TestContext.Current.CancellationToken);
                Assert.NotNull(service);
                ClientServiceDocument? serviceView = null;
                while (DateTimeOffset.UtcNow < deadline)
                {
                    using var response = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/client-services/{service.ServiceId}", Xunit.TestContext.Current.CancellationToken);
                    if (response.StatusCode == HttpStatusCode.OK)
                    {
                        serviceView = await response.Content.ReadFromJsonAsync<ClientServiceDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                        if (serviceView?.Status == "active")
                            break;
                    }
                    await Task.Delay(250, TestContext.Current.CancellationToken);
                }
                Assert.Equal("active", serviceView?.Status);
                using var splitServiceRevision = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/client-service-revision?service_id={service.ServiceId}&revision=1", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, splitServiceRevision.StatusCode);

                using var boundaryCreated = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/programs/{registration.ProgramId}/boundary", new
                {
                    content = new
                    {
                        statement = "Split-host service boundary",
                        engagement_stage = "readiness",
                        trust_services_categories = new List<string> { "security" },
                        entries = new object[]
                        {
                            new
                            {
                                entry_id = Uuid.CreateVersion4().ToString(),
                                kind = "inclusion",
                                subject_type = "service",
                                subject = "Service A",
                                governed_record_id = service.ServiceId,
                                owner_reference = "Compliance lead",
                                rationale = "It handles customer requests.",
                                unresolved = false,
                            },
                            new
                            {
                                entry_id = Uuid.CreateVersion4().ToString(),
                                kind = "assumption",
                                subject_type = "provider",
                                subject = "Pending hosting provider",
                                governed_record_id = (string?)null,
                                owner_reference = "Compliance lead",
                                rationale = "Confirm provider scope before assessment.",
                                unresolved = true,
                            },
                        },
                    },
                }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, boundaryCreated.StatusCode);
                var boundary = await boundaryCreated.Content
                    .ReadFromJsonAsync<BoundaryRegistrationDocument>(cancellationToken: TestContext.Current.CancellationToken);
                Assert.NotNull(boundary);
                BoundaryDocument? boundaryView = null;
                while (DateTimeOffset.UtcNow < deadline)
                {
                    using var response = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/boundaries/{boundary.BoundaryId}", Xunit.TestContext.Current.CancellationToken);
                    if (response.StatusCode == HttpStatusCode.OK)
                    {
                        boundaryView = await response.Content.ReadFromJsonAsync<BoundaryDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                        if (boundaryView?.Draft?.Revision == 1)
                            break;
                    }
                    await Task.Delay(250, TestContext.Current.CancellationToken);
                }
                Assert.Equal(boundary.DraftVersionId, boundaryView?.Draft?.VersionId);
                Assert.Equal(1, boundaryView?.Revision);
                using var currentBoundaryRevision = await owner.ForTenant(tenant.TenantId).GetAsync(
                    $"/v1/boundaries/{boundary.BoundaryId}?minimum_revision=1", Xunit.TestContext.Current.CancellationToken);
                using var futureBoundaryRevision = await owner.ForTenant(tenant.TenantId).GetAsync(
                    $"/v1/boundaries/{boundary.BoundaryId}?minimum_revision=2", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, currentBoundaryRevision.StatusCode);
                Assert.Equal(HttpStatusCode.Conflict, futureBoundaryRevision.StatusCode);
                using var currentBoundarySetup = await owner.ForTenant(tenant.TenantId).GetAsync(
                    $"/v1/setup-work?program_id={registration.ProgramId}&boundary_id={boundary.BoundaryId}&minimum_boundary_revision=1", Xunit.TestContext.Current.CancellationToken);
                using var futureBoundarySetup = await owner.ForTenant(tenant.TenantId).GetAsync(
                    $"/v1/setup-work?program_id={registration.ProgramId}&boundary_id={boundary.BoundaryId}&minimum_boundary_revision=2", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, currentBoundarySetup.StatusCode);
                Assert.Equal(HttpStatusCode.Conflict, futureBoundarySetup.StatusCode);
                using var splitVersion = await owner.ForTenant(tenant.TenantId).GetAsync(
                    $"/v1/boundary-versions/{boundary.DraftVersionId}?boundary_id={boundary.BoundaryId}&minimum_boundary_revision=1", Xunit.TestContext.Current.CancellationToken);
                using var splitVersions = await owner.ForTenant(tenant.TenantId).GetAsync(
                    $"/v1/boundary-versions?boundary_id={boundary.BoundaryId}&minimum_boundary_revision=1", Xunit.TestContext.Current.CancellationToken);
                using var splitEffective = await owner.ForTenant(tenant.TenantId).GetAsync(
                    $"/v1/boundaries/{boundary.BoundaryId}/effective-version?effective_on=2027-01-01&minimum_boundary_revision=1", Xunit.TestContext.Current.CancellationToken);
                using var splitFutureVersion = await owner.ForTenant(tenant.TenantId).GetAsync(
                    $"/v1/boundary-versions/{boundary.DraftVersionId}?boundary_id={boundary.BoundaryId}&minimum_boundary_revision=2", Xunit.TestContext.Current.CancellationToken);
                using var splitFutureVersions = await owner.ForTenant(tenant.TenantId).GetAsync(
                    $"/v1/boundary-versions?boundary_id={boundary.BoundaryId}&minimum_boundary_revision=2", Xunit.TestContext.Current.CancellationToken);
                using var splitFutureEffective = await owner.ForTenant(tenant.TenantId).GetAsync(
                    $"/v1/boundaries/{boundary.BoundaryId}/effective-version?effective_on=2027-01-01&minimum_boundary_revision=2", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.NotFound, splitVersion.StatusCode);
                Assert.Equal(HttpStatusCode.OK, splitVersions.StatusCode);
                Assert.Equal(HttpStatusCode.NotFound, splitEffective.StatusCode);
                Assert.Equal(HttpStatusCode.Conflict, splitFutureVersion.StatusCode);
                Assert.Equal(HttpStatusCode.Conflict, splitFutureVersions.StatusCode);
                Assert.Equal(HttpStatusCode.Conflict, splitFutureEffective.StatusCode);
                ProgramSetupDocument? draftSetup = null;
                while (DateTimeOffset.UtcNow < deadline)
                {
                    using var response = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/setup-work?program_id={registration.ProgramId}", Xunit.TestContext.Current.CancellationToken);
                    if (response.StatusCode == HttpStatusCode.OK)
                    {
                        draftSetup = await response.Content.ReadFromJsonAsync<ProgramSetupDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                        if (draftSetup?.Items.Any(item => item.Code == "approve_system_boundary") == true)
                            break;
                    }
                    await Task.Delay(250, TestContext.Current.CancellationToken);
                }
                Assert.Contains(draftSetup?.Items ?? [], item =>
                    item.Code == "approve_system_boundary" && item.SourceId == boundary.BoundaryId);
                Assert.Contains(draftSetup?.Items ?? [], item =>
                    item.Code == "resolve_scope_references" && item.SourceId == boundary.BoundaryId);
                Assert.DoesNotContain(draftSetup?.Items ?? [], item => item.Code == "define_system_boundary");
                using var secondBoundaryCreated = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/programs/{registration.ProgramId}/boundary", new
                {
                    content = new
                    {
                        statement = "Second split-host boundary",
                        engagement_stage = "readiness",
                        trust_services_categories = SecurityCategory,
                        entries = Array.Empty<object>(),
                    },
                }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.Conflict, secondBoundaryCreated.StatusCode);
                using var boundedSetupResponse = await owner.ForTenant(tenant.TenantId).GetAsync(
                    $"/v1/setup-work?program_id={registration.ProgramId}&boundary_limit=1", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, boundedSetupResponse.StatusCode);
                var boundedSetup = await boundedSetupResponse.Content
                    .ReadFromJsonAsync<ProgramSetupDocument>(cancellationToken: TestContext.Current.CancellationToken);
                Assert.NotNull(boundedSetup);
                Assert.Null(boundedSetup.NextBoundaryCursor);
                Assert.Equal(boundary.BoundaryId, Assert.Single(boundedSetup.Items,
                    item => item.Code == "approve_system_boundary").SourceId);
                Assert.DoesNotContain(boundedSetup.Items, item => item.Code == "define_system_boundary");
                using var invalidSetupCursor = await owner.ForTenant(tenant.TenantId).GetAsync(
                    $"/v1/setup-work?program_id={registration.ProgramId}&boundary_limit=1&boundary_cursor=not-a-cursor", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.BadRequest, invalidSetupCursor.StatusCode);

                using var emptyProgramCreated = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/programs/{Uuid.CreateVersion4()}", new { name = "Program without scoped services", plan }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, emptyProgramCreated.StatusCode);
                var emptyProgram = await emptyProgramCreated.Content
                    .ReadFromJsonAsync<ProgramRegistrationDocument>(cancellationToken: TestContext.Current.CancellationToken);
                Assert.NotNull(emptyProgram);
                using var emptyBoundaryCreated = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/programs/{emptyProgram.ProgramId}/boundary", new
                {
                    content = new
                    {
                        statement = "Boundary without services",
                        engagement_stage = "readiness",
                        trust_services_categories = SecurityCategory,
                        entries = Array.Empty<object>(),
                    },
                }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, emptyBoundaryCreated.StatusCode);
                ProgramSetupDocument? emptySetup = null;
                deadline = DateTimeOffset.UtcNow.AddSeconds(120);
                while (DateTimeOffset.UtcNow < deadline)
                {
                    using var response = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/setup-work?program_id={emptyProgram.ProgramId}", Xunit.TestContext.Current.CancellationToken);
                    if (response.StatusCode == HttpStatusCode.OK)
                    {
                        emptySetup = await response.Content.ReadFromJsonAsync<ProgramSetupDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                        if (emptySetup?.Items.Any(item => item.Code == "approve_system_boundary") == true)
                            break;
                    }
                    await Task.Delay(250, TestContext.Current.CancellationToken);
                }
                Assert.Contains(emptySetup?.Items ?? [], item => item.Code == "approve_system_boundary");
                Assert.Contains(emptySetup?.Items ?? [], item => item.Code == "identify_scoped_services");
                Assert.DoesNotContain(emptySetup?.Items ?? [], item => item.Code == "define_system_boundary");
                Assert.DoesNotContain(emptySetup?.Items ?? [], item => item.SourceId == boundary.BoundaryId);

                using var otherProgramCreated = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/programs/{Uuid.CreateVersion4()}", new { name = "Other program", plan }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, otherProgramCreated.StatusCode);
                var otherProgram = await otherProgramCreated.Content
                    .ReadFromJsonAsync<ProgramRegistrationDocument>(cancellationToken: TestContext.Current.CancellationToken);
                Assert.NotNull(otherProgram);
                var unrelatedBoundaryDeadline = DateTimeOffset.UtcNow.AddSeconds(120);
                HttpStatusCode unrelatedBoundaryStatus = default;
                while (DateTimeOffset.UtcNow < unrelatedBoundaryDeadline)
                {
                    using var unrelatedBoundarySetup = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/setup-work?program_id={otherProgram.ProgramId}&boundary_id={boundary.BoundaryId}&minimum_boundary_revision=1", Xunit.TestContext.Current.CancellationToken);
                    if (unrelatedBoundarySetup.StatusCode == HttpStatusCode.NotFound)
                    {
                        unrelatedBoundaryStatus = unrelatedBoundarySetup.StatusCode;
                        break;
                    }

                    Assert.Equal(HttpStatusCode.Conflict, unrelatedBoundarySetup.StatusCode);
                    Assert.Equal("true", unrelatedBoundarySetup.Headers
                        .GetValues("Portia-Transient").Single());
                    await Task.Delay(250, TestContext.Current.CancellationToken);
                }
                Assert.Equal(HttpStatusCode.NotFound, unrelatedBoundaryStatus);
                using var crossProgramBoundary = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/programs/{otherProgram.ProgramId}/boundary", new
                {
                    content = new
                    {
                        statement = "Wrong program service",
                        engagement_stage = "readiness",
                        trust_services_categories = SecurityCategory,
                        entries = new[]
                            {
                                new
                                {
                                    entry_id = Uuid.CreateVersion4().ToString(),
                                    kind = "inclusion",
                                    subject_type = "service",
                                    subject = "Service A",
                                    governed_record_id = service.ServiceId,
                                    owner_reference = "Compliance lead",
                                    rationale = "The service is owned by another program.",
                                    unresolved = false,
                                },
                            },
                    },
                }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.Conflict, crossProgramBoundary.StatusCode);
            }
        }
        finally
        {
            await worker.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task ShouldReturnTransientSetupWorkGivenStoppedSplitWorker()
    {
        // Arrange
        var applicationName = $"compliance-setup-work-split-{Guid.NewGuid():N}";
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = "Development",
        });
        builder.Configuration["Fitz:Endpoint"] = broker.WebSocketEndpoint;
        builder.Configuration["Fitz:ApplicationName"] = applicationName;
        builder.Configuration["Fitz:StartupTimeoutSeconds"] = "30";
        builder.Services.AddCompliance(builder.Configuration, developerAuthentication: true).AddWorkers();
        using var worker = builder.Build();
        await worker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        IHost? restartedWorker = null;

        try
        {
            await using var factory = E2EAppFactory.Create(broker, applicationName);
            var priorMode = TestHostMode.Current;
            HttpClient owner;
            HttpClient outsider;
            try
            {
                TestHostMode.Set("api");
                owner = factory.CreateClient();
                outsider = factory.CreateClient();
            }
            finally
            {
                TestHostMode.Set(priorMode);
            }
            using (owner)
            using (outsider)
            {
                await TenantInvitationTestSupport.LoginAsync(owner,
                    $"setup-work-owner-{Guid.NewGuid():N}@example.com");
                await TenantInvitationTestSupport.LoginAsync(outsider,
                    $"setup-work-outsider-{Guid.NewGuid():N}@example.com");
                using var tenantResponse = await owner.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
                {
                    name = "Setup work split tenant",
                    slug = $"setup-work-{Guid.NewGuid():N}"[..24],
                }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.Created, tenantResponse.StatusCode);
                var tenant = await tenantResponse.Content.ReadFromJsonAsync<TenantRegistrationDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                Assert.NotNull(tenant);
                await TeamAuthorityE2ESupport.WaitForFounderAdministrationAsync(owner, tenant.TenantId);
                var plan = new
                {
                    target_readiness_date = "2027-01-31",
                    target_type_i_as_of_date = "2027-03-31",
                    target_type_ii_start_date = "2027-04-01",
                    target_type_ii_end_date = "2028-03-31",
                    readiness_advisor = "Setup work advisor",
                    audit_firm = (string?)null,
                };
                ProgramRegistrationDocument? registration = null;
                var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
                while (DateTimeOffset.UtcNow < deadline)
                {
                    using var response = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/programs/{Uuid.CreateVersion4()}", new { name = "Setup work program", plan }, cancellationToken: TestContext.Current.CancellationToken);
                    if (response.StatusCode == HttpStatusCode.OK)
                    {
                        registration = await response.Content.ReadFromJsonAsync<ProgramRegistrationDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                        break;
                    }
                    Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                        await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
                    await Task.Delay(250, TestContext.Current.CancellationToken);
                }
                Assert.NotNull(registration);
                ProgramSetupDocument? initialSetup = null;
                while (DateTimeOffset.UtcNow < deadline)
                {
                    using var response = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/setup-work?program_id={registration.ProgramId}", Xunit.TestContext.Current.CancellationToken);
                    if (response.StatusCode == HttpStatusCode.OK)
                    {
                        initialSetup = await response.Content.ReadFromJsonAsync<ProgramSetupDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                        if (initialSetup?.Items.Any(item => item.Code == "define_system_boundary") == true)
                            break;
                    }
                    await Task.Delay(250, TestContext.Current.CancellationToken);
                }
                Assert.Contains(initialSetup?.Items ?? [], item => item.Code == "define_system_boundary");

                // Act
                await worker.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                using var boundaryResponse = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/programs/{registration.ProgramId}/boundary", new
                {
                    content = new
                    {
                        statement = "Pending setup work boundary",
                        engagement_stage = "readiness",
                        trust_services_categories = SecurityCategory,
                        entries = Array.Empty<object>(),
                    },
                }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, boundaryResponse.StatusCode);

                // Assert
                using (var pending = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/setup-work?program_id={registration.ProgramId}", Xunit.TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.Conflict, pending.StatusCode);
                    Assert.Equal("true", pending.Headers.GetValues("Portia-Transient").Single());
                }
                var setupToolInput = new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenant.TenantId,
                    ["program_id"] = registration.ProgramId,
                };
                await using (var ownerMcp = await McpScenario.ConnectAsync(owner,
                                 new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
                {
                    var pending = await ownerMcp.When("bdgrz.program.setup-work.get", setupToolInput, Xunit.TestContext.Current.CancellationToken)
                        .ExpectFailure("Conflict");
                    var structured = Assert.IsType<JsonElement>(pending.Error);
                    Assert.True(structured.GetProperty("isTransient").GetBoolean());
                }
                using (var undisclosed = await outsider.ForTenant(tenant.TenantId).GetAsync($"/v1/setup-work?program_id={registration.ProgramId}", Xunit.TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.NotFound, undisclosed.StatusCode);
                    Assert.Equal("false", undisclosed.Headers.GetValues("Portia-Transient").Single());
                }
                await using (var outsiderMcp = await McpScenario.ConnectAsync(outsider,
                                 new Uri(outsider.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
                {
                    var undisclosed = await outsiderMcp.When("bdgrz.program.setup-work.get", setupToolInput, Xunit.TestContext.Current.CancellationToken)
                        .ExpectFailure();
                    Assert.False(Assert.IsType<JsonElement>(undisclosed.Error)
                        .GetProperty("isTransient").GetBoolean());
                }

                restartedWorker = BuildWorker(applicationName);
                await restartedWorker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                deadline = DateTimeOffset.UtcNow.AddSeconds(120);
                ProgramSetupDocument? recovered = null;
                while (DateTimeOffset.UtcNow < deadline)
                {
                    using var response = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/setup-work?program_id={registration.ProgramId}", Xunit.TestContext.Current.CancellationToken);
                    if (response.StatusCode == HttpStatusCode.OK)
                    {
                        recovered = await response.Content.ReadFromJsonAsync<ProgramSetupDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                        if (recovered?.Items.Any(item => item.Code == "approve_system_boundary") == true)
                            break;
                    }
                    else
                        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
                    await Task.Delay(250, TestContext.Current.CancellationToken);
                }
                Assert.Contains(recovered?.Items ?? [], item => item.Code == "approve_system_boundary");
                await using var recoveredMcp = await McpScenario.ConnectAsync(owner,
                    new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);
                _ = await recoveredMcp.When("bdgrz.program.setup-work.get", setupToolInput, Xunit.TestContext.Current.CancellationToken)
                    .ExpectSuccess();
            }
        }
        finally
        {
            if (restartedWorker is not null)
            {
                await restartedWorker.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                restartedWorker.Dispose();
            }
        }
    }

    [Fact]
    public async Task ShouldKeepProgramChangesScopedGivenTwoTenants()
    {
        // Arrange
        await using var factory = E2EAppFactory.Create(broker);
        using var owner = factory.CreateClient();
        using var outsider = factory.CreateClient();
        await TenantInvitationTestSupport.LoginAsync(owner, $"program-owner-{Guid.NewGuid():N}@example.com");
        await TenantInvitationTestSupport.LoginAsync(outsider, $"program-outsider-{Guid.NewGuid():N}@example.com");

        // Act
        using var tenantResponse = await owner.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
        {
            name = "Program E2E",
            slug = $"program-{Guid.NewGuid():N}"[..24],
        }, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Created, tenantResponse.StatusCode);
        var tenant = await tenantResponse.Content.ReadFromJsonAsync<TenantRegistrationDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.NotNull(tenant);
        var tenantId = Uuid.Parse(tenant.TenantId, CultureInfo.InvariantCulture);
        await TeamAuthorityE2ESupport.WaitForFounderAdministrationAsync(owner, tenantId);
        var create = new
        {
            name = "SOC 2 program",
            plan = new
            {
                target_readiness_date = "2027-01-31",
                target_type_i_as_of_date = "2027-03-31",
                target_type_ii_start_date = "2027-04-01",
                target_type_ii_end_date = "2028-03-31",
                readiness_advisor = "Advisor A",
                audit_firm = (string?)null,
            },
        };
        ProgramRegistrationDocument? registration = null;
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/programs/{Uuid.CreateVersion4()}", create, Xunit.TestContext.Current.CancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                registration = await response.Content.ReadFromJsonAsync<ProgramRegistrationDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                break;
            }
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.NotNull(registration);

        ProgramDocument? projected = null;
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenantId).GetAsync($"/v1/programs/{registration.ProgramId}", Xunit.TestContext.Current.CancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                projected = await response.Content.ReadFromJsonAsync<ProgramDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                if (projected?.Revision == 1)
                    break;
            }
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.Equal("SOC 2 program", projected?.Name);
        Assert.Equal("readiness", projected?.Stage);
        Assert.Equal("type_i", projected?.NextStage);
        Assert.Equal(["readiness", "type_i", "type_ii"],
            projected?.StagePlan.Select(stage => stage.Stage));
        Assert.Equal("Advisor A", projected?.Plan.ReadinessAdvisor);
        using var futureProgramRevision = await owner.ForTenant(tenantId).GetAsync($"/v1/programs/{registration.ProgramId}?minimum_revision=2", Xunit.TestContext.Current.CancellationToken);
        using var invalidProgramRevision = await owner.ForTenant(tenantId).GetAsync($"/v1/programs/{registration.ProgramId}?minimum_revision=0", Xunit.TestContext.Current.CancellationToken);
        using var missingProgramRevision = await owner.ForTenant(tenantId).GetAsync(
            $"/v1/programs/{Uuid.CreateVersion4()}?minimum_revision=1", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, futureProgramRevision.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidProgramRevision.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingProgramRevision.StatusCode);
        using var setupResponse = await owner.ForTenant(tenantId).GetAsync($"/v1/setup-work?program_id={registration.ProgramId}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, setupResponse.StatusCode);
        var setup = await setupResponse.Content.ReadFromJsonAsync<ProgramSetupDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.Contains(setup?.Items ?? [], item => item.Code == "define_system_boundary");
        using var invalidSetupRevision = await owner.ForTenant(tenantId).GetAsync(
            $"/v1/setup-work?program_id={registration.ProgramId}&minimum_program_revision=0", Xunit.TestContext.Current.CancellationToken);
        using var unpairedBoundaryRevision = await owner.ForTenant(tenantId).GetAsync(
            $"/v1/setup-work?program_id={registration.ProgramId}&minimum_boundary_revision=1", Xunit.TestContext.Current.CancellationToken);
        using var missingBoundaryRevision = await owner.ForTenant(tenantId).GetAsync(
            $"/v1/setup-work?program_id={registration.ProgramId}&boundary_id={Uuid.CreateVersion4()}&minimum_boundary_revision=1", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, invalidSetupRevision.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, unpairedBoundaryRevision.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingBoundaryRevision.StatusCode);
        using var deniedSetup = await outsider.ForTenant(tenantId).GetAsync($"/v1/setup-work?program_id={registration.ProgramId}", Xunit.TestContext.Current.CancellationToken);
        using var deniedFreshSetup = await outsider.ForTenant(tenantId).GetAsync(
            $"/v1/setup-work?program_id={registration.ProgramId}&minimum_program_revision=1", Xunit.TestContext.Current.CancellationToken);
        using var missingSetup = await outsider.ForTenant(tenantId).GetAsync($"/v1/setup-work?program_id={Uuid.CreateVersion4()}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, deniedSetup.StatusCode);
        Assert.Equal(deniedSetup.StatusCode, missingSetup.StatusCode);
        Assert.Equal(deniedSetup.StatusCode, deniedFreshSetup.StatusCode);
        var setupToolInput = new Dictionary<string, object?>
        {
            ["tenant_id"] = tenantId,
            ["program_id"] = registration.ProgramId,
        };
        await using (var ownerMcp = await McpScenario.ConnectAsync(owner,
                         new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
        {
            _ = await ownerMcp.When("bdgrz.program.setup-work.get", setupToolInput, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
        }
        await using (var outsiderMcp = await McpScenario.ConnectAsync(outsider,
                         new Uri(outsider.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
        {
            _ = await outsiderMcp.When("bdgrz.program.setup-work.get", setupToolInput, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
        }

        using var denied = await outsider.ForTenant(tenantId).GetAsync($"/v1/programs/{registration.ProgramId}", Xunit.TestContext.Current.CancellationToken);
        using var deniedFresh = await outsider.ForTenant(tenantId).GetAsync($"/v1/programs/{registration.ProgramId}?minimum_revision=1", Xunit.TestContext.Current.CancellationToken);
        using var missing = await outsider.ForTenant(tenantId).GetAsync($"/v1/programs/{Uuid.CreateVersion4()}", Xunit.TestContext.Current.CancellationToken);
        using var deniedList = await outsider.ForTenant(tenantId).GetAsync("/v1/programs", Xunit.TestContext.Current.CancellationToken);
        using var deniedCreate = await outsider.ForTenant(tenantId).PutAsJsonAsync($"/v1/programs/{Uuid.CreateVersion4()}", create, Xunit.TestContext.Current.CancellationToken);
        using var deniedRevise = await outsider.ForTenant(tenantId).PutAsJsonAsync($"/v1/revisions/{Uuid.CreateVersion4()}", new
        {
            program_id = registration.ProgramId,
            expected_revision = 1,
            name = "Unauthorized change",
            plan = create.plan,
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        Assert.Equal(denied.StatusCode, deniedFresh.StatusCode);
        Assert.Equal(denied.StatusCode, missing.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deniedList.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deniedCreate.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deniedRevise.StatusCode);

        using var revised = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/revisions/{Uuid.CreateVersion4()}", new
        {
            program_id = registration.ProgramId,
            expected_revision = 1,
            name = "SOC 2 continuing program",
            plan = new
            {
                target_readiness_date = "2027-02-15",
                target_type_i_as_of_date = "2027-03-31",
                target_type_ii_start_date = "2027-04-01",
                target_type_ii_end_date = "2028-03-31",
                readiness_advisor = "Advisor B",
                audit_firm = (string?)null,
            },
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, revised.StatusCode);
        using var stale = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/revisions/{Uuid.CreateVersion4()}", new
        {
            program_id = registration.ProgramId,
            expected_revision = 1,
            name = "Stale program",
            plan = create.plan,
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        var staleRevisionDetail = "The program changed. Current revision: 2. Reload it and retry.";
        Assert.Contains(staleRevisionDetail, await stale.Content.ReadAsStringAsync(TestContext.Current.CancellationToken),
            StringComparison.Ordinal);
        using var invalidCreate = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/programs/{Uuid.CreateVersion4()}", new { name = "", plan = create.plan }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, invalidCreate.StatusCode);
        Assert.Contains("A program requires a name.",
            await invalidCreate.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
        using var invalidCurrent = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/revisions/{Uuid.CreateVersion4()}", new
        {
            program_id = registration.ProgramId,
            expected_revision = 2,
            name = "",
            plan = create.plan,
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, invalidCurrent.StatusCode);
        Assert.Contains("A program requires a name.",
            await invalidCurrent.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
        await using (var commandMcp = await McpScenario.ConnectAsync(owner,
                         new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
        {
            var invalidCreateMcp = await commandMcp.When("bdgrz.program.create",
                new Dictionary<string, object?>
                {
                    ["program_id"] = Uuid.CreateVersion4().ToString(),
                    ["tenant_id"] = tenant.TenantId,
                    ["name"] = "",
                    ["plan"] = create.plan,
                }, Xunit.TestContext.Current.CancellationToken).ExpectFailure("Validation");
            Assert.Equal("A program requires a name.", Assert.IsType<JsonElement>(
                invalidCreateMcp.Error).GetProperty("message").GetString());
            var staleMcp = await commandMcp.When("bdgrz.program.revise",
                new Dictionary<string, object?>
                {
                    ["command_id"] = Uuid.CreateVersion4().ToString(),
                    ["tenant_id"] = tenant.TenantId,
                    ["program_id"] = registration.ProgramId,
                    ["expected_revision"] = 1,
                    ["name"] = "",
                    ["plan"] = create.plan,
                }, Xunit.TestContext.Current.CancellationToken).ExpectFailure("Conflict");
            Assert.Equal(staleRevisionDetail, Assert.IsType<JsonElement>(
                staleMcp.Error).GetProperty("message").GetString());
        }

        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenantId).GetAsync($"/v1/programs/{registration.ProgramId}", Xunit.TestContext.Current.CancellationToken);
            projected = await response.Content.ReadFromJsonAsync<ProgramDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            if (projected?.Revision == 2)
                break;
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.Equal(2, projected?.Revision);
        using var currentProgramRevision = await owner.ForTenant(tenantId).GetAsync($"/v1/programs/{registration.ProgramId}?minimum_revision=2", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, currentProgramRevision.StatusCode);
        Assert.Equal("SOC 2 continuing program", projected?.Name);
        Assert.Equal("Advisor B", projected?.Plan.ReadinessAdvisor);
        using var revisionsResponse = await owner.ForTenant(tenantId).GetAsync($"/v1/revisions?program_id={registration.ProgramId}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, revisionsResponse.StatusCode);
        var revisions = await revisionsResponse.Content.ReadFromJsonAsync<ProgramRevisionPageDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.Equal([1L, 2L], revisions?.Items.Select(item => item.Revision));
        Assert.Equal("Advisor A", revisions?.Items[0].Plan.ReadinessAdvisor);
        Assert.Equal("Advisor B", revisions?.Items[1].Plan.ReadinessAdvisor);
        Assert.All(revisions?.Items ?? [], item => Assert.False(string.IsNullOrWhiteSpace(item.ActorDisplay)));
        using var exactRevision = await owner.ForTenant(tenantId).GetAsync($"/v1/program-revision?program_id={registration.ProgramId}&revision=1", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, exactRevision.StatusCode);
        var immutableRevision = await exactRevision.Content.ReadFromJsonAsync<ProgramRevisionDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.Equal("Advisor A", immutableRevision?.Plan.ReadinessAdvisor);
        using var anchoredHistory = await owner.ForTenant(tenantId).GetAsync(
            $"/v1/revisions?program_id={registration.ProgramId}&minimum_program_revision=2", Xunit.TestContext.Current.CancellationToken);
        using var futureHistory = await owner.ForTenant(tenantId).GetAsync(
            $"/v1/revisions?program_id={registration.ProgramId}&minimum_program_revision=3", Xunit.TestContext.Current.CancellationToken);
        using var invalidHistory = await owner.ForTenant(tenantId).GetAsync(
            $"/v1/revisions?program_id={registration.ProgramId}&minimum_program_revision=0", Xunit.TestContext.Current.CancellationToken);
        using var futureExact = await owner.ForTenant(tenantId).GetAsync($"/v1/program-revision?program_id={registration.ProgramId}&revision=3", Xunit.TestContext.Current.CancellationToken);
        using var invalidExact = await owner.ForTenant(tenantId).GetAsync($"/v1/program-revision?program_id={registration.ProgramId}&revision=0", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, anchoredHistory.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, futureHistory.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidHistory.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, futureExact.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidExact.StatusCode);
        var exactToolInput = new Dictionary<string, object?>
        {
            ["tenant_id"] = tenantId,
            ["program_id"] = registration.ProgramId,
            ["revision"] = 1,
        };
        await using (var ownerMcp = await McpScenario.ConnectAsync(owner,
                         new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
        {
            _ = await ownerMcp.When("bdgrz.program.revision.get", exactToolInput, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
        }
        await using (var outsiderMcp = await McpScenario.ConnectAsync(outsider,
                         new Uri(outsider.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
        {
            _ = await outsiderMcp.When("bdgrz.program.revision.get", exactToolInput, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
        }
        using var firstRevisionPage = await owner.ForTenant(tenantId).GetAsync($"/v1/revisions?program_id={registration.ProgramId}&limit=1", Xunit.TestContext.Current.CancellationToken);
        var firstRevision = await firstRevisionPage.Content.ReadFromJsonAsync<ProgramRevisionPageDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(1, Assert.Single(firstRevision?.Items ?? []).Revision);
        Assert.False(string.IsNullOrWhiteSpace(firstRevision?.NextCursor));
        using var nextRevisionPage = await owner.ForTenant(tenantId).GetAsync(
            $"/v1/revisions?program_id={registration.ProgramId}&limit=1&cursor={Uri.EscapeDataString(firstRevision.NextCursor)}", Xunit.TestContext.Current.CancellationToken);
        var nextRevision = await nextRevisionPage.Content.ReadFromJsonAsync<ProgramRevisionPageDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(2, Assert.Single(nextRevision?.Items ?? []).Revision);
        using var deniedRevisions = await outsider.ForTenant(tenantId).GetAsync($"/v1/revisions?program_id={registration.ProgramId}", Xunit.TestContext.Current.CancellationToken);
        using var deniedExactRevision = await outsider.ForTenant(tenantId).GetAsync($"/v1/program-revision?program_id={registration.ProgramId}&revision=1", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, deniedRevisions.StatusCode);
        Assert.Equal(deniedRevisions.StatusCode, deniedExactRevision.StatusCode);
        using var listed = await owner.ForTenant(tenantId).GetAsync("/v1/programs", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
        var page = await listed.Content.ReadFromJsonAsync<ProgramPageDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.Single(page?.Items ?? []);

        using var secondTenantResponse = await owner.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
        {
            name = "Second Program Tenant",
            slug = $"second-program-{Guid.NewGuid():N}"[..24],
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, secondTenantResponse.StatusCode);
        var secondTenant = await secondTenantResponse.Content
            .ReadFromJsonAsync<TenantRegistrationDocument>(cancellationToken: TestContext.Current.CancellationToken);
        Assert.NotNull(secondTenant);
        await TeamAuthorityE2ESupport.WaitForFounderAdministrationAsync(owner,
            secondTenant.TenantId);
        ProgramRegistrationDocument? secondRegistration = null;
        deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(secondTenant.TenantId).PutAsJsonAsync($"/v1/programs/{Uuid.CreateVersion4()}", new { name = "Second tenant program", plan = create.plan }, cancellationToken: TestContext.Current.CancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                secondRegistration = await response.Content
                    .ReadFromJsonAsync<ProgramRegistrationDocument>(cancellationToken: TestContext.Current.CancellationToken);
                break;
            }
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.NotNull(secondRegistration);
        ProgramPageDocument? firstTenantPrograms = null;
        ProgramPageDocument? secondTenantPrograms = null;
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var firstList = await owner.ForTenant(tenantId).GetAsync("/v1/programs", Xunit.TestContext.Current.CancellationToken);
            using var secondList = await owner.ForTenant(secondTenant.TenantId).GetAsync("/v1/programs", Xunit.TestContext.Current.CancellationToken);
            firstTenantPrograms = await firstList.Content.ReadFromJsonAsync<ProgramPageDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            secondTenantPrograms = await secondList.Content.ReadFromJsonAsync<ProgramPageDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            if (firstTenantPrograms?.Items.Count == 1 && secondTenantPrograms?.Items.Count == 1)
                break;
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.Equal("SOC 2 continuing program", Assert.Single(firstTenantPrograms?.Items ?? []).Name);
        Assert.Equal("Second tenant program", Assert.Single(secondTenantPrograms?.Items ?? []).Name);
        using var wrongTenantRevision = await owner.ForTenant(secondTenant.TenantId).GetAsync(
            $"/v1/program-revision?program_id={registration.ProgramId}&revision=1", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, wrongTenantRevision.StatusCode);

        using var conflictingTenant = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/programs/{Uuid.CreateVersion4()}", new
        {
            tenant_id = secondTenant.TenantId,
            name = "Conflicting tenant body",
            plan = create.plan,
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, conflictingTenant.StatusCode);
        ProgramPageDocument? firstAfterConflict = null;
        ProgramPageDocument? secondAfterConflict = null;
        deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var firstList = await owner.ForTenant(tenantId).GetAsync("/v1/programs", Xunit.TestContext.Current.CancellationToken);
            using var secondList = await owner.ForTenant(secondTenant.TenantId).GetAsync("/v1/programs", Xunit.TestContext.Current.CancellationToken);
            firstAfterConflict = await firstList.Content.ReadFromJsonAsync<ProgramPageDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            secondAfterConflict = await secondList.Content.ReadFromJsonAsync<ProgramPageDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            if (firstAfterConflict?.Items.Count == 2 || secondAfterConflict?.Items.Count == 2)
                break;
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.Equal(2, firstAfterConflict?.Items.Count);
        Assert.Single(secondAfterConflict?.Items ?? []);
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
        builder.Services.AddCompliance(builder.Configuration, developerAuthentication: true).AddWorkers();
        return builder.Build();
    }

    sealed record TenantRegistrationDocument([property: JsonPropertyName("tenant_id")] string TenantId);
    sealed record ProgramRegistrationDocument([property: JsonPropertyName("program_id")] string ProgramId);
    sealed record ClientServiceRegistrationDocument(
        [property: JsonPropertyName("service_id")] string ServiceId);
    sealed record ClientServiceDocument(string Status);
    sealed record BoundaryRegistrationDocument(
        [property: JsonPropertyName("boundary_id")] string BoundaryId,
        [property: JsonPropertyName("draft_version_id")] string DraftVersionId);
    sealed record BoundaryDocument(BoundaryDraftDocument? Draft, long Revision);
    sealed record BoundaryDraftDocument(
        [property: JsonPropertyName("version_id")] string VersionId, long Revision);
    sealed record ProgramPlanDocument([property: JsonPropertyName("readiness_advisor")] string? ReadinessAdvisor);
    sealed record ProgramDocument(string Name, string Stage,
        [property: JsonPropertyName("next_stage")] string? NextStage, long Revision,
        ProgramPlanDocument Plan,
        [property: JsonPropertyName("stage_plan")] IReadOnlyList<ProgramStageDocument> StagePlan);
    sealed record ProgramStageDocument(string Stage,
        [property: JsonPropertyName("advance_when")] string AdvanceWhen);
    sealed record ProgramPageDocument(IReadOnlyList<ProgramDocument> Items);
    sealed record ProgramRevisionPageDocument(IReadOnlyList<ProgramRevisionDocument> Items,
        [property: JsonPropertyName("nextCursor")] string? NextCursor);
    sealed record ProgramRevisionDocument(long Revision, ProgramPlanDocument Plan,
        [property: JsonPropertyName("actor_display")] string ActorDisplay);
    sealed record ProgramSetupDocument(IReadOnlyList<ProgramSetupItemDocument> Items,
        [property: JsonPropertyName("next_boundary_cursor")] string? NextBoundaryCursor);
    sealed record ProgramSetupItemDocument(string Code,
        [property: JsonPropertyName("source_id")] string? SourceId);
}
