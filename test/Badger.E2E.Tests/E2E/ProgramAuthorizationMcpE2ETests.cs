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
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Services;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.Programs.Events;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Work.Authorizers;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class ProgramAuthorizationMcpE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldApplyAndRevokeProgramScopedTeamAccessGivenHttpAndMcpHosts(bool splitHosts)
    {
        // Arrange
        var applicationName = $"compliance-team-access-{Guid.NewGuid():N}";
        var worker = splitHosts ? BuildWorker(applicationName) : null;
        if (worker is not null)
            await worker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);

        try
        {
            await using var factory = E2EAppFactory.Create(broker, applicationName);
            var priorMode = TestHostMode.Current;
            HttpClient administrator;
            HttpClient member;
            try
            {
                TestHostMode.Set(splitHosts ? "api" : "in-process");
                administrator = factory.CreateClient();
                member = factory.CreateClient();
            }
            finally
            {
                TestHostMode.Set(priorMode);
            }

            using (administrator)
            using (member)
            {
                var administratorUserId = await TenantInvitationTestSupport.LoginAsync(administrator,
                    $"team-admin-{Guid.NewGuid():N}@example.com");
                var memberUserId = await TenantInvitationTestSupport.LoginAsync(member,
                    $"team-member-{Guid.NewGuid():N}@example.com");
                using var registered = await administrator.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
                {
                    name = "Team access lifecycle",
                    slug = $"team-access-{Guid.NewGuid():N}"[..24],
                }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
                using var tenantDocument = JsonDocument.Parse(
                    await registered.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
                var tenantId = Uuid.Parse(tenantDocument.RootElement.GetProperty("tenant_id")
                    .GetString()!, CultureInfo.InvariantCulture);
                await WaitForPermissionsAsync(administrator, tenantId, administratorUserId,
                    BuiltInRbac.TenantAdministrationRole, RbacPermissions.TenantRbacManage);
                await TeamAuthorityE2ESupport.WaitForFounderAdministrationAsync(administrator,
                    tenantId);
                var plan = Plan("Team access lifecycle");
                using var firstCreated = await administrator.ForTenant(tenantId).PutAsJsonAsync($"/v1/programs/{Uuid.CreateVersion4()}", new { name = "P1", plan }, cancellationToken: TestContext.Current.CancellationToken);
                using var secondCreated = await administrator.ForTenant(tenantId).PutAsJsonAsync($"/v1/programs/{Uuid.CreateVersion4()}", new { name = "P2", plan }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, firstCreated.StatusCode);
                Assert.Equal(HttpStatusCode.OK, secondCreated.StatusCode);
                using var firstDocument = JsonDocument.Parse(
                    await firstCreated.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
                using var secondDocument = JsonDocument.Parse(
                    await secondCreated.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
                var firstProgramId = firstDocument.RootElement.GetProperty("program_id").GetString()!;
                var secondProgramId = secondDocument.RootElement.GetProperty("program_id").GetString()!;
                await WaitForProgramAsync(administrator.ForTenant(tenantId), $"/v1/programs/{firstProgramId}", 1);
                await WaitForProgramAsync(administrator.ForTenant(tenantId), $"/v1/programs/{secondProgramId}", 1);

                var memberId = Uuid.Parse(memberUserId, CultureInfo.InvariantCulture);
                await using (var scope = (worker?.Services ?? factory.Services).CreateAsyncScope())
                {
                    var registeredMember = await scope.ServiceProvider.GetRequiredService<IRequestBus>()
                        .DispatchAsync(new RegisterMember(Uuid.CreateVersion4(), tenantId, memberId), new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);
                    Assert.True(registeredMember.IsSuccess);
                }
                var deniedDeadline = DateTimeOffset.UtcNow.AddSeconds(120);
                var standingDenied = false;
                string? lastStandingResponse = null;
                while (DateTimeOffset.UtcNow < deniedDeadline)
                {
                    using var response = await member.ForTenant(tenantId).GetAsync($"/v1/programs/{firstProgramId}", Xunit.TestContext.Current.CancellationToken);
                    if (response.StatusCode == HttpStatusCode.Forbidden)
                    {
                        standingDenied = true;
                        break;
                    }
                    lastStandingResponse = $"{(int)response.StatusCode} " +
                        await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
                    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
                    await Task.Delay(250, TestContext.Current.CancellationToken);
                }
                Assert.True(standingDenied,
                    $"The member did not reach an active state without a team; last GET: {lastStandingResponse}");

                var roleId = BuiltInRbac.ViewerRoleId(tenantId);
                var tenantMemberId = RbacIds.Member(tenantId, memberId);
                var teamId = Uuid.CreateVersion4();
                await DefineProgramTeamAsync(administrator.ForTenant(tenantId), teamId, roleId, firstProgramId);
                using (var assigned = await MembershipRequests.AssignTeamMemberAsync(factory.Services, administrator,
                           tenantId, teamId, tenantMemberId))
                    Assert.Equal(HttpStatusCode.OK, assigned.StatusCode);
                await WaitForTeamMemberAsync(administrator.ForTenant(tenantId), teamId, tenantMemberId, true);

                // Act
                await WaitForProgramAsync(member.ForTenant(tenantId), $"/v1/programs/{firstProgramId}", 1);
                using (var allowed = await member.ForTenant(tenantId).GetAsync($"/v1/programs/{firstProgramId}", Xunit.TestContext.Current.CancellationToken))
                    Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
                using (var denied = await member.ForTenant(tenantId).GetAsync($"/v1/programs/{secondProgramId}", Xunit.TestContext.Current.CancellationToken))
                    Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
                await using var memberMcp = await McpScenario.ConnectAsync(member,
                    new Uri(member.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);
                _ = await memberMcp.When("bdgrz.program.get", new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantId.ToString(),
                    ["program_id"] = firstProgramId,
                }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
                _ = await memberMcp.When("bdgrz.program.get", new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantId.ToString(),
                    ["program_id"] = secondProgramId,
                }, Xunit.TestContext.Current.CancellationToken).ExpectFailure("Forbidden");
                using (var access = await administrator.ForTenant(tenantId).GetAsync($"/v1/members/{memberUserId}/access", Xunit.TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.OK, access.StatusCode);
                    using var document = JsonDocument.Parse(await access.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
                    var path = Assert.Single(document.RootElement.GetProperty("paths").EnumerateArray());
                    Assert.Equal(teamId.ToString(), path.GetProperty("team_id").GetString());
                    Assert.Equal(roleId.ToString(), path.GetProperty("role_id").GetString());
                    Assert.Equal("program", path.GetProperty("scope").GetProperty("kind").GetString());
                    Assert.Equal(firstProgramId, path.GetProperty("scope").GetProperty("id").GetString());
                    Assert.Contains(RbacPermissions.TenantAccess,
                        path.GetProperty("permissions")
                            .EnumerateArray().Select(permission => permission.GetString()));
                    Assert.Empty(document.RootElement.GetProperty("effective_permissions")
                        .EnumerateArray());
                }

                var checkpointIdentity = new CheckpointIdentity("TeamMemberDirectory",
                    EventStreamPattern.ForPattern(tenantId.ToString()));
                await using var checkpointScope = factory.Services.CreateAsyncScope();
                var directory = checkpointScope.ServiceProvider
                    .GetRequiredService<ITeamMemberDirectoryProjection>();
                var beforeRevocation = await directory.LoadCheckpointAsync(checkpointIdentity, Xunit.TestContext.Current.CancellationToken);
                if (splitHosts)
                {
                    await worker!.StopAsync(TestContext.Current.CancellationToken);
                    worker.Dispose();
                    worker = null;
                }
                using (var removed = await MembershipRequests.RemoveTeamMemberAsync(factory.Services, administrator,
                           tenantId, teamId, tenantMemberId))
                    Assert.Equal(HttpStatusCode.OK, removed.StatusCode);
                if (splitHosts)
                {
                    var duringLag = await directory.LoadCheckpointAsync(checkpointIdentity, Xunit.TestContext.Current.CancellationToken);
                    Assert.Equal(beforeRevocation.Cursor, duringLag.Cursor);
                    var pending = false;
                    await foreach (var record in checkpointScope.ServiceProvider
                                       .GetRequiredService<IEventStore>()
                                       .ReadAsync(EventStreamPattern.ForPattern(tenantId.ToString()),
                                           duringLag.Cursor, CancellationToken.None))
                        pending |= record.Event is TeamMemberRemoved removedFact &&
                            removedFact.TeamId == teamId && removedFact.MemberId == tenantMemberId;
                    Assert.True(pending);
                }
                using (var denied = await member.ForTenant(tenantId).GetAsync($"/v1/programs/{firstProgramId}", Xunit.TestContext.Current.CancellationToken))
                    Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
                _ = await memberMcp.When("bdgrz.program.get", new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantId.ToString(),
                    ["program_id"] = firstProgramId,
                }, Xunit.TestContext.Current.CancellationToken).ExpectFailure("Forbidden");
                using (var access = await administrator.ForTenant(tenantId).GetAsync($"/v1/members/{memberUserId}/access", Xunit.TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.OK, access.StatusCode);
                    using var document = JsonDocument.Parse(await access.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
                    Assert.Empty(document.RootElement.GetProperty("paths").EnumerateArray());
                    Assert.DoesNotContain(RbacPermissions.TenantAccess,
                        document.RootElement.GetProperty("effective_permissions")
                            .EnumerateArray().Select(permission => permission.GetString()));
                }
                if (splitHosts)
                {
                    worker = BuildWorker(applicationName);
                    await worker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                }
                await WaitForTeamMemberAsync(administrator.ForTenant(tenantId), teamId, tenantMemberId, false);

                // Assert
                var history = await ReadTeamMemberFactsAsync(factory.Services, tenantId, teamId, tenantMemberId);
                Assert.Equal(2, history.Count);
                var assignedEvent = Assert.IsType<TeamMemberAssigned>(history[0]);
                var removedEvent = Assert.IsType<TeamMemberRemoved>(history[1]);
                Assert.Equal(administratorUserId, assignedEvent.Operation.Actor.Id);
                Assert.Equal(administratorUserId, removedEvent.Operation.Actor.Id);
                Assert.Equal(assignedEvent.Metadata.EventId, removedEvent.AssignmentEventId);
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldAllowProgramMcpFlowAndDenyManagementGivenSameTenantParticipant(
        bool splitHosts)
    {
        // Arrange
        var applicationName = $"compliance-program-auth-mcp-{Guid.NewGuid():N}";
        IHost? worker = null;
        if (splitHosts)
        {
            worker = BuildWorker(applicationName);
            await worker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        }

        try
        {
            await using var factory = E2EAppFactory.Create(broker, applicationName);
            var priorMode = TestHostMode.Current;
            HttpClient administrator;
            HttpClient participant;
            try
            {
                TestHostMode.Set(splitHosts ? "api" : "in-process");
                administrator = factory.CreateClient();
                participant = factory.CreateClient();
            }
            finally
            {
                TestHostMode.Set(priorMode);
            }
            using (administrator)
            using (participant)
            {
                var administratorId = await TenantInvitationTestSupport.LoginAsync(administrator,
                    $"program-admin-{Guid.NewGuid():N}@example.com");
                var participantEmail = $"program-participant-{Guid.NewGuid():N}@example.com";
                var participantId = await TenantInvitationTestSupport.LoginAsync(participant,
                    participantEmail);
                using var tenantResponse = await administrator.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
                {
                    name = "Program authorization MCP",
                    slug = $"program-mcp-{Guid.NewGuid():N}"[..24],
                }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.Created, tenantResponse.StatusCode);
                var tenant = await tenantResponse.Content.ReadFromJsonAsync<TenantDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                Assert.NotNull(tenant);
                var tenantId = Uuid.Parse(tenant.TenantId, CultureInfo.InvariantCulture);
                await WaitForPermissionsAsync(administrator, tenantId, administratorId,
                    BuiltInRbac.TenantAdministrationRole, RbacPermissions.ProgramManage);
                await TeamAuthorityE2ESupport.WaitForFounderAdministrationAsync(administrator, tenantId);

                var plan = Plan("Administrator");
                var createInput = new Dictionary<string, object?>
                {
                    ["program_id"] = Uuid.CreateVersion4().ToString(),
                    ["tenant_id"] = tenant.TenantId,
                    ["name"] = "MCP managed program",
                    ["plan"] = plan,
                };
                await using var administratorMcp = await McpScenario.ConnectAsync(administrator,
                    new Uri(administrator.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);

                // Act: create, read, and list using the machine-facing contract.
                var created = await administratorMcp.When("bdgrz.program.create", createInput, Xunit.TestContext.Current.CancellationToken)
                    .ExpectSuccess();
                var registration = Assert.IsType<JsonElement>(created.StructuredJson)
                    .GetProperty("result");
                var programId = Assert.IsType<string>(registration.GetProperty("program_id")
                    .GetString());
                await WaitForProgramAsync(administrator.ForTenant(tenantId), $"/v1/programs/{programId}", 1);
                var readInput = new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenant.TenantId,
                    ["program_id"] = programId,
                    ["minimum_revision"] = 1,
                };
                var read = await administratorMcp.When("bdgrz.program.get", readInput, Xunit.TestContext.Current.CancellationToken)
                    .ExpectSuccess();
                var current = Assert.IsType<JsonElement>(read.StructuredJson).GetProperty("result");
                Assert.Equal("MCP managed program", current.GetProperty("name").GetString());
                Assert.Equal(1, current.GetProperty("revision").GetInt64());
                var listInput = new Dictionary<string, object?> { ["tenant_id"] = tenant.TenantId };
                var list = await administratorMcp.When("bdgrz.program.list", listInput, Xunit.TestContext.Current.CancellationToken)
                    .ExpectSuccess();
                var programs = Assert.IsType<JsonElement>(list.StructuredJson).GetProperty("result");
                Assert.Equal(programId, Assert.Single(programs.GetProperty("items").EnumerateArray())
                    .GetProperty("program_id").GetString());

                // Accept a same-tenant member with tenant.access but no program.manage.
                var participantInvitationId = Uuid.CreateVersion4();
                using var invited = await administrator.ForTenant(tenantId).PutAsJsonAsync($"/v1/member-invitations/{participantInvitationId}", new
                {
                    email_address = participantEmail,
                    built_in_role = BuiltInRbac.ComplianceParticipationRole,
                }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, invited.StatusCode);
                var delivery = splitHosts
                    ? worker!.Services.GetRequiredService<MockTenantInvitationDelivery>()
                    : factory.Services.GetRequiredService<MockTenantInvitationDelivery>();
                string? token = null;
                var deliveryDeadline = DateTimeOffset.UtcNow.AddSeconds(120);
                while (DateTimeOffset.UtcNow < deliveryDeadline &&
                       !delivery.TryGetLatest(tenantId, participantEmail, out token))
                    await Task.Delay(250, TestContext.Current.CancellationToken);
                Assert.NotNull(token);
                await TenantInvitationTestSupport.VerifyEmailAsync(factory, participant,
                    participantId, participantEmail,
                    splitHosts ? worker!.Services.GetRequiredService<MockEmailChallengeDelivery>() : null);
                await WaitForInvitationDeliveryAsync(administrator, tenantId, participantEmail);
                using var accepted = await participant.ForTenant(tenantId).PutAsJsonAsync($"/v1/invitations/{participantInvitationId}/acceptance", new { email_address = participantEmail, token }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
                var effectivePermissions = await WaitForPermissionsAsync(administrator,
                    tenantId, participantId, BuiltInRbac.ComplianceParticipationRole,
                    RbacPermissions.TenantAccess);
                Assert.DoesNotContain(RbacPermissions.ProgramManage, effectivePermissions);
                var participantMemberId = RbacIds.Member(tenantId,
                    Uuid.Parse(participantId, CultureInfo.InvariantCulture));
                await using var participantMcp = await McpScenario.ConnectAsync(participant,
                    new Uri(participant.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);

                // The participant may read the platform criteria catalog; selecting an edition is denied below.
                using var participantEditions = await participant.ForTenant(tenantId).GetAsync("/v1/criteria-catalog-editions", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, participantEditions.StatusCode);
                string editionId;
                using (var editionsBody = JsonDocument.Parse(
                           await participantEditions.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)))
                    editionId = Assert.Single(editionsBody.RootElement.EnumerateArray())
                        .GetProperty("edition_id").GetString()!;
                using var participantEntry = await participant.ForTenant(tenantId).GetAsync($"/v1/criteria-catalog-entries?edition_id={editionId}&identifier=CC6.1", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, participantEntry.StatusCode);
                _ = await participantMcp.When("bdgrz.criteria.entries.list",
                    new Dictionary<string, object?>
                    {
                        ["tenant_id"] = tenant.TenantId,
                        ["edition_id"] = editionId,
                        ["limit"] = 5,
                    }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();

                // The Standard Users team reaches every program, so leave it for a team scoped to one program.
                using (var left = await MembershipRequests.RemoveTeamMemberAsync(factory.Services, administrator,
                           tenantId, BuiltInRbac.StandardUsersTeamId(tenantId), participantMemberId))
                    Assert.Equal(HttpStatusCode.OK, left.StatusCode);
                using (var standingPermissionDenied = await participant.ForTenant(tenantId).GetAsync($"/v1/programs/{programId}", Xunit.TestContext.Current.CancellationToken))
                    Assert.Equal(HttpStatusCode.Forbidden, standingPermissionDenied.StatusCode);
                var teamId = Uuid.CreateVersion4();
                await DefineProgramTeamAsync(administrator.ForTenant(tenantId), teamId,
                    BuiltInRbac.ComplianceParticipationRoleId(tenantId), programId);
                using (var assigned = await MembershipRequests.AssignTeamMemberAsync(factory.Services, administrator,
                           tenantId, teamId, participantMemberId))
                    Assert.Equal(HttpStatusCode.OK, assigned.StatusCode);
                await WaitForTeamMemberAsync(administrator.ForTenant(tenantId), teamId, participantMemberId, true);

                using var participantRead = await participant.ForTenant(tenantId).GetAsync($"/v1/programs/{programId}", Xunit.TestContext.Current.CancellationToken);
                using var participantList = await participant.ForTenant(tenantId).GetAsync("/v1/programs", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, participantRead.StatusCode);
                Assert.Equal(HttpStatusCode.OK, participantList.StatusCode);
                using (var readBody = JsonDocument.Parse(
                           await participantRead.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)))
                {
                    Assert.Equal(tenant.TenantId,
                        readBody.RootElement.GetProperty("tenant_id").GetString());
                    Assert.Equal(programId,
                        readBody.RootElement.GetProperty("program_id").GetString());
                    Assert.Equal("MCP managed program",
                        readBody.RootElement.GetProperty("name").GetString());
                }
                using (var listBody = JsonDocument.Parse(
                           await participantList.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)))
                {
                    var item = Assert.Single(listBody.RootElement.GetProperty("items")
                        .EnumerateArray());
                    Assert.Equal(programId, item.GetProperty("program_id").GetString());
                }
                using var deniedCreate = await participant.ForTenant(tenantId).PutAsJsonAsync($"/v1/programs/{Uuid.CreateVersion4()}", new { name = "Unauthorized program", plan }, cancellationToken: TestContext.Current.CancellationToken);
                using var deniedRevise = await participant.ForTenant(tenantId).PutAsJsonAsync($"/v1/revisions/{Uuid.CreateVersion4()}", new { program_id = programId, expected_revision = 1, name = "Unauthorized revision", plan }, cancellationToken: TestContext.Current.CancellationToken);

                var participantMcpRead = await participantMcp.When("bdgrz.program.get", readInput, Xunit.TestContext.Current.CancellationToken)
                    .ExpectSuccess();
                var participantMcpProgram = Assert.IsType<JsonElement>(
                    participantMcpRead.StructuredJson).GetProperty("result");
                Assert.Equal(programId, participantMcpProgram.GetProperty("program_id").GetString());
                Assert.Equal("MCP managed program",
                    participantMcpProgram.GetProperty("name").GetString());
                var participantMcpList = await participantMcp.When("bdgrz.program.list", listInput, Xunit.TestContext.Current.CancellationToken)
                    .ExpectSuccess();
                var participantMcpPage = Assert.IsType<JsonElement>(
                    participantMcpList.StructuredJson).GetProperty("result");
                Assert.Equal(programId, Assert.Single(participantMcpPage.GetProperty("items")
                    .EnumerateArray()).GetProperty("program_id").GetString());
                var deniedMcpCreate = participantMcp.When("bdgrz.program.create",
                    new Dictionary<string, object?>
                    {
                        ["program_id"] = Uuid.CreateVersion4().ToString(),
                        ["tenant_id"] = tenant.TenantId,
                        ["name"] = "Unauthorized MCP program",
                        ["plan"] = plan,
                    }, Xunit.TestContext.Current.CancellationToken);
                var reviseInput = new Dictionary<string, object?>
                {
                    ["command_id"] = Uuid.CreateVersion4().ToString(),
                    ["tenant_id"] = tenant.TenantId,
                    ["program_id"] = programId,
                    ["expected_revision"] = 1,
                    ["name"] = "MCP revised program",
                    ["plan"] = Plan("Reviser"),
                };
                var deniedMcpRevise = participantMcp.When("bdgrz.program.revise", reviseInput, Xunit.TestContext.Current.CancellationToken);

                using var deniedSelect = await participant.ForTenant(tenantId).PutAsJsonAsync($"/v1/criteria-edition/selections/{Uuid.CreateVersion4()}", new { program_id = programId, expected_revision = 1, edition_id = editionId }, cancellationToken: TestContext.Current.CancellationToken);
                var selectInput = new Dictionary<string, object?>
                {
                    ["command_id"] = Uuid.CreateVersion4().ToString(),
                    ["tenant_id"] = tenant.TenantId,
                    ["program_id"] = programId,
                    ["expected_revision"] = 1,
                    ["edition_id"] = editionId,
                };
                var deniedMcpSelect = participantMcp.When("bdgrz.program.criteria.select",
                    selectInput, Xunit.TestContext.Current.CancellationToken);

                // Assert: every participant write is denied and none reaches the source stream.
                Assert.Equal(HttpStatusCode.Forbidden, deniedCreate.StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, deniedRevise.StatusCode);
                _ = await deniedMcpCreate.ExpectFailure("Forbidden");
                _ = await deniedMcpRevise.ExpectFailure("Forbidden");
                Assert.Equal(HttpStatusCode.Forbidden, deniedSelect.StatusCode);
                _ = await deniedMcpSelect.ExpectFailure("Forbidden");
                var sourceEvents = new List<object>();
                await foreach (var record in factory.Services.GetRequiredService<IEventStore>()
                                   .ReadAsync(EventStreamPattern.ForPattern(tenantId.ToString(),
                                           "programs"), EventCursor.Start, CancellationToken.None))
                {
                    sourceEvents.Add(record.Event);
                }
                var createdEvent = Assert.IsType<ProgramCreated>(Assert.Single(sourceEvents));
                Assert.Equal(programId, createdEvent.ProgramId.ToString());
                using (var unchanged = JsonDocument.Parse(
                           await participant.ForTenant(tenantId).GetStringAsync($"/v1/programs/{programId}", cancellationToken: Xunit.TestContext.Current.CancellationToken)))
                {
                    Assert.Equal(1, unchanged.RootElement.GetProperty("revision").GetInt64());
                    Assert.Equal("MCP managed program",
                        unchanged.RootElement.GetProperty("name").GetString());
                }

                // The administrator can revise through MCP; denied requests did not write.
                _ = await administratorMcp.When("bdgrz.program.revise", reviseInput, Xunit.TestContext.Current.CancellationToken)
                    .ExpectSuccess();
                await WaitForProgramAsync(administrator.ForTenant(tenantId), $"/v1/programs/{programId}", 2);
                readInput["minimum_revision"] = 2;
                var revisedRead = await administratorMcp.When("bdgrz.program.get", readInput, Xunit.TestContext.Current.CancellationToken)
                    .ExpectSuccess();
                var revised = Assert.IsType<JsonElement>(revisedRead.StructuredJson)
                    .GetProperty("result");
                Assert.Equal("MCP revised program", revised.GetProperty("name").GetString());
                Assert.Equal(2, revised.GetProperty("revision").GetInt64());
                var revisedList = await administratorMcp.When("bdgrz.program.list", listInput, Xunit.TestContext.Current.CancellationToken)
                    .ExpectSuccess();
                var listed = Assert.IsType<JsonElement>(revisedList.StructuredJson)
                    .GetProperty("result");
                var onlyProgram = Assert.Single(listed.GetProperty("items").EnumerateArray());
                Assert.Equal(programId, onlyProgram.GetProperty("program_id").GetString());
                Assert.Equal(2, onlyProgram.GetProperty("revision").GetInt64());

                using var secondCreated = await administrator.ForTenant(tenantId).PutAsJsonAsync($"/v1/programs/{Uuid.CreateVersion4()}", new { name = "Second program", plan }, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, secondCreated.StatusCode);
                using var secondDocument = JsonDocument.Parse(
                    await secondCreated.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
                var secondProgramId = secondDocument.RootElement.GetProperty("program_id").GetString()!;
                await WaitForProgramAsync(administrator.ForTenant(tenantId), $"/v1/programs/{secondProgramId}", 1);
                using (var differentProgram = await participant.ForTenant(tenantId).GetAsync($"/v1/programs/{secondProgramId}", Xunit.TestContext.Current.CancellationToken))
                    Assert.Equal(HttpStatusCode.Forbidden, differentProgram.StatusCode);
                _ = await participantMcp.When("bdgrz.program.get", new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenant.TenantId,
                    ["program_id"] = secondProgramId,
                }, Xunit.TestContext.Current.CancellationToken).ExpectFailure("Forbidden");
                using (var missingProgram = await participant.ForTenant(tenantId).GetAsync(
                           $"/v1/programs/{Uuid.CreateVersion4()}", Xunit.TestContext.Current.CancellationToken))
                    Assert.Equal(HttpStatusCode.NotFound, missingProgram.StatusCode);

                var checkpointIdentity = new CheckpointIdentity("TeamMemberDirectory",
                    EventStreamPattern.ForPattern(tenantId.ToString()));
                await using var checkpointScope = factory.Services.CreateAsyncScope();
                var directory = checkpointScope.ServiceProvider
                    .GetRequiredService<ITeamMemberDirectoryProjection>();
                var checkpointBeforeRevoke = await directory.LoadCheckpointAsync(checkpointIdentity, Xunit.TestContext.Current.CancellationToken);
                if (splitHosts)
                {
                    await worker!.StopAsync(TestContext.Current.CancellationToken);
                    worker.Dispose();
                    worker = null;
                }

                using (var removed = await MembershipRequests.RemoveTeamMemberAsync(factory.Services, administrator,
                           tenantId, teamId, participantMemberId))
                    Assert.Equal(HttpStatusCode.OK, removed.StatusCode);
                if (splitHosts)
                {
                    var checkpointDuringLag = await directory.LoadCheckpointAsync(checkpointIdentity, Xunit.TestContext.Current.CancellationToken);
                    Assert.Equal(checkpointBeforeRevoke.Cursor, checkpointDuringLag.Cursor);
                    var pendingRevoke = false;
                    await foreach (var record in checkpointScope.ServiceProvider
                                       .GetRequiredService<IEventStore>()
                                       .ReadAsync(EventStreamPattern.ForPattern(tenantId.ToString()),
                                           checkpointDuringLag.Cursor, CancellationToken.None))
                        pendingRevoke |= record.Event is TeamMemberRemoved removedFact &&
                            removedFact.TeamId == teamId && removedFact.MemberId == participantMemberId;
                    Assert.True(pendingRevoke);
                }
                using (var revokedRead = await participant.ForTenant(tenantId).GetAsync($"/v1/programs/{programId}", Xunit.TestContext.Current.CancellationToken))
                    Assert.Equal(HttpStatusCode.Forbidden, revokedRead.StatusCode);
                _ = await participantMcp.When("bdgrz.program.get", readInput, Xunit.TestContext.Current.CancellationToken)
                    .ExpectFailure("Forbidden");
                using (var accessResponse = await administrator.ForTenant(tenantId).GetAsync($"/v1/members/{participantId}/access", Xunit.TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.OK, accessResponse.StatusCode);
                    using var accessDocument = JsonDocument.Parse(
                        await accessResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
                    Assert.Empty(accessDocument.RootElement.GetProperty("paths").EnumerateArray());
                }

                if (splitHosts)
                {
                    worker = BuildWorker(applicationName);
                    await worker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                }
                await WaitForTeamMemberAsync(administrator.ForTenant(tenantId), teamId, participantMemberId, false);
                _ = await administratorMcp.When("bdgrz.rbac.team-member.assign",
                    await TeamMemberArgumentsAsync(factory.Services, tenantId, teamId, participantMemberId),
                    Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
                await WaitForTeamMemberAsync(administrator.ForTenant(tenantId), teamId, participantMemberId, true);
                using (var restoredRead = await participant.ForTenant(tenantId).GetAsync($"/v1/programs/{programId}", Xunit.TestContext.Current.CancellationToken))
                    Assert.Equal(HttpStatusCode.OK, restoredRead.StatusCode);
                _ = await administratorMcp.When("bdgrz.rbac.team-member.remove",
                    await TeamMemberArgumentsAsync(factory.Services, tenantId, teamId, participantMemberId),
                    Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
                using (var deniedAgain = await participant.ForTenant(tenantId).GetAsync($"/v1/programs/{programId}", Xunit.TestContext.Current.CancellationToken))
                    Assert.Equal(HttpStatusCode.Forbidden, deniedAgain.StatusCode);
                await WaitForTeamMemberAsync(administrator.ForTenant(tenantId), teamId, participantMemberId, false);
                var history = await ReadTeamMemberFactsAsync(factory.Services, tenantId, teamId, participantMemberId);
                Assert.Collection(history,
                    fact => Assert.IsType<TeamMemberAssigned>(fact),
                    fact => Assert.IsType<TeamMemberRemoved>(fact),
                    fact => Assert.IsType<TeamMemberAssigned>(fact),
                    fact => Assert.IsType<TeamMemberRemoved>(fact));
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

    static async Task<IReadOnlyList<string>> WaitForPermissionsAsync(HttpClient administrator,
        Uuid tenantId, string userId, string role, string requiredPermission)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        string? lastObservation = null;
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await administrator.ForTenant(tenantId).GetAsync($"/v1/members/{userId}/access?expected_built_in_role={role}");
            if (response.StatusCode == HttpStatusCode.OK)
            {
                var access = await response.Content.ReadFromJsonAsync<MemberAccessDocument>();
                if (access?.EffectivePermissions.Contains(requiredPermission) == true)
                    return access.EffectivePermissions;
                lastObservation = $"200 OK; effective permissions: " +
                    string.Join(", ", access?.EffectivePermissions ?? []);
            }
            else
                lastObservation = $"{(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}";
            await Task.Delay(250);
        }
        throw new TimeoutException($"Member {userId} in tenant {tenantId} did not acquire " +
            $"{requiredPermission}; last access response: {lastObservation}");
    }

    static async Task WaitForProgramAsync(TenantHttpClient client, string path, long revision)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        string? lastObservation = null;
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync($"{path}{(path.Contains('?') ? '&' : '?')}minimum_revision={revision}");
            if (response.StatusCode == HttpStatusCode.OK)
            {
                var program = await response.Content.ReadFromJsonAsync<ProgramDocument>();
                if (program?.Revision == revision)
                    return;
                lastObservation = $"200 OK; revision {program?.Revision}";
            }
            else
                lastObservation = $"{(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}";
            await Task.Delay(250);
        }
        throw new TimeoutException($"Program {path} did not reach revision {revision}; " +
            $"last GET: {lastObservation}");
    }

    static async Task WaitForInvitationDeliveryAsync(HttpClient administrator, Uuid tenantId,
        string email)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await administrator.ForTenant(tenantId).GetAsync($"/v1/member-invitations?email_address={Uri.EscapeDataString(email)}");
            if (response.StatusCode == HttpStatusCode.OK)
            {
                using var body = await JsonDocument.ParseAsync(
                    await response.Content.ReadAsStreamAsync());
                if (body.RootElement.GetProperty("items").EnumerateArray().Any(item =>
                        item.GetProperty("delivery_status").GetString() == "delivered"))
                    return;
            }
            await Task.Delay(250);
        }
        throw new TimeoutException("The invitation delivery outcome did not project.");
    }

    /// <summary>Defines a team whose only role applies to one program.</summary>
    static async Task DefineProgramTeamAsync(TenantHttpClient administrator, Uuid teamId, Uuid roleId, string programId)
    {
        using var defined = await administrator.PutAsJsonAsync($"/v1/teams/{teamId}", new { name = "Program team" });
        Assert.Equal(HttpStatusCode.OK, defined.StatusCode);
        using var assigned = await administrator.PutAsJsonAsync($"/v1/teams/{teamId}/role-assignments/{roleId}", new
        {
            expected_revision = 0,
            scope = new { kind = "program", id = programId },
        });
        Assert.Equal(HttpStatusCode.OK, assigned.StatusCode);

        // The access explanation names the team from its directory.
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        string? lastObservation = null;
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await administrator.GetAsync($"/v1/teams/{teamId}");
            if (response.StatusCode == HttpStatusCode.OK)
                return;
            lastObservation = $"{(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}";
            await Task.Delay(250);
        }
        throw new TimeoutException($"Team {teamId} did not project; last GET: {lastObservation}");
    }

    static async Task WaitForTeamMemberAsync(TenantHttpClient administrator, Uuid teamId, Uuid memberId, bool listed)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        string? lastObservation = null;
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await administrator.GetAsync($"/v1/teams/{teamId}/members");
            var body = await response.Content.ReadAsStringAsync();
            lastObservation = $"{(int)response.StatusCode} {body}";
            if (response.StatusCode == HttpStatusCode.OK)
            {
                using var document = JsonDocument.Parse(body);
                if (document.RootElement.GetProperty("items").EnumerateArray().Any(item =>
                        item.GetProperty("member_id").GetString() == memberId.ToString()) == listed)
                    return;
            }
            await Task.Delay(250);
        }
        throw new TimeoutException($"Member {memberId} of team {teamId} did not project as " +
            $"{(listed ? "listed" : "removed")}; last GET: {lastObservation}");
    }

    static async Task<Dictionary<string, object?>> TeamMemberArgumentsAsync(IServiceProvider services, Uuid tenantId,
        Uuid teamId, Uuid memberId)
    {
        var member = await MembershipRequests.ReadAsync(services, tenantId, memberId);
        var assignment = await MembershipRequests.ReadAssignmentAsync(services, tenantId, teamId, memberId);
        return new Dictionary<string, object?>
        {
            ["tenant_id"] = tenantId.ToString(),
            ["team_id"] = teamId.ToString(),
            ["member_id"] = memberId.ToString(),
            ["member_episode_id"] = member.EpisodeId.ToString(),
            ["expected_assignment_revision"] = assignment.Revision,
            ["expected_assignment_generation"] = assignment.Generation,
        };
    }

    static async Task<List<DomainEvent>> ReadTeamMemberFactsAsync(IServiceProvider services, Uuid tenantId, Uuid teamId,
        Uuid memberId)
    {
        var facts = new List<DomainEvent>();
        await foreach (var record in services.GetRequiredService<IEventStore>()
                           .ReadAsync(new TeamMember(tenantId, teamId, memberId).Stream, 0))
            facts.Add(record.Event);
        return facts;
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

    static object Plan(string advisor) => new
    {
        target_readiness_date = "2027-01-31",
        target_type_i_as_of_date = "2027-03-31",
        target_type_ii_start_date = "2027-04-01",
        target_type_ii_end_date = "2028-03-31",
        readiness_advisor = advisor,
        audit_firm = (string?)null,
    };

    sealed record TenantDocument([property: JsonPropertyName("tenant_id")] string TenantId);
    sealed record MemberAccessDocument([property: JsonPropertyName("effective_permissions")]
        IReadOnlyList<string> EffectivePermissions);
    sealed record ProgramDocument(long Revision);
}
