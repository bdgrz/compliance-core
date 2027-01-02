using Badger.Tests.Testing;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Net.Security;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Controls.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Services;
using Badger.Features.UserIdentities.Contracts;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Projections;
using Badger.Features.Boundaries.Models;
using Badger.Features.Controls.Events;
using Badger.Features.Controls.Models;
using Badger.Features.Exports.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Projections;
using Badger.Features.Tenants.Readers;
using Badger.Features.Work.Authorizers;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class TenantInvitationE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    [Fact]
    public async Task ShouldApplyExplicitFirstControlAuthorityGivenPersonallyAcceptedDeliveredLeadInvitation()
    {
        // Arrange
        await using var inbox = new LoopbackSmtpInbox(connectionCount: 1, lifetime: TimeSpan.FromMinutes(3));
        var tokenKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
#pragma warning disable SYSLIB0014
        var previousValidation = ServicePointManager.ServerCertificateValidationCallback;
        ServicePointManager.ServerCertificateValidationCallback = (_, certificate, _, errors) =>
            certificate is not null
            && errors is SslPolicyErrors.None or SslPolicyErrors.RemoteCertificateChainErrors
            && certificate.GetRawCertData().AsSpan().SequenceEqual(inbox.Certificate.RawData);
#pragma warning restore SYSLIB0014
        try
        {
            // This nonparallel broker collection owns the callback until the standalone
            // host and its delivery worker stop. Only identity verification is mocked.
            await using var factory = E2EAppFactory.Create(broker).WithWebHostBuilder(host =>
            {
                host.ConfigureServices(services => services.AddPortia().AddWorkers());
                host.UseSetting("Compliance:EmailDelivery:Mode", "smtp");
                host.UseSetting("Compliance:EmailDelivery:Smtp:Host", "127.0.0.1");
                host.UseSetting("Compliance:EmailDelivery:Smtp:Port", inbox.Port.ToString(CultureInfo.InvariantCulture));
                host.UseSetting("Compliance:EmailDelivery:Smtp:FromAddress", "sender@example.com");
                host.UseSetting("Compliance:EmailDelivery:ActiveTokenKeyId", "delivered-invitation-test");
                host.UseSetting("Compliance:EmailDelivery:TokenKeys:delivered-invitation-test", tokenKey);
                host.ConfigureTestServices(services => services.AddSingleton<IEmailChallengeDelivery>(
                    provider => provider.GetRequiredService<MockEmailChallengeDelivery>()));
            });
            using var administrator = factory.CreateClient();
            Assert.IsType<SmtpTenantInvitationDelivery>(factory.Services.GetRequiredService<ITenantInvitationDelivery>());
            Assert.IsType<MockEmailChallengeDelivery>(factory.Services.GetRequiredService<IEmailChallengeDelivery>());
            var administratorEmail = $"delivered-admin-{Guid.NewGuid():N}@example.com";
            var administratorId = await TenantInvitationTestSupport.LoginAsync(administrator, administratorEmail);
            await TenantInvitationTestSupport.VerifyEmailAsync(factory, administrator, administratorId, administratorEmail);
            var registration = await RegisterJourneyTenantAsync(administrator, "Delivered invitation");
            var tenantId = Uuid.Parse(registration.TenantId, CultureInfo.InvariantCulture);
            await WaitForMemberAccessReadyAsync(factory, administrator.ForTenant(tenantId), tenantId, administratorId,
                BuiltInRbac.AdministratorsTeamId(tenantId), RbacPermissions.TenantRbacManage,
                $"/v1/members/{administratorId}");
            var programId = await CreateJourneyProgramAsync(administrator, tenantId);
            var originalContent = JourneyControlContent("Review access quarterly");
            var changedContent = JourneyControlContent("Review access monthly");
            using var created = await administrator.ForTenant(tenantId).PutAsJsonAsync("/v1/controls/INVITE-01", new { program_id = programId, content = JourneyContentRequest(originalContent) }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, created.StatusCode);
            var controlId = (await created.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: Xunit.TestContext.Current.CancellationToken))
                .GetProperty("control_id").GetString();
            Assert.NotNull(controlId);
            var originalDraft = await WaitForJourneyDraftAsync(administrator.ForTenant(tenantId), $"/v1/controls/{controlId}/draft?program_id={programId}", 1);
            var sourceBeforeInvitation = await ReadJourneyEventsAsync(factory, tenantId, "controls");
            Assert.Single(sourceBeforeInvitation);
            Assert.Single(await ReadJourneyEventsAsync(factory, tenantId, "rbac-team-members"));
            var otherRegistration = await RegisterJourneyTenantAsync(administrator, "Other invitation organization");
            var otherTenantId = Uuid.Parse(otherRegistration.TenantId, CultureInfo.InvariantCulture);
            var recipientEmail = $"delivered-lead-{Guid.NewGuid():N}@example.com";

            // Act
            var invitationId = Uuid.CreateVersion4();
            using var invited = await administrator.ForTenant(tenantId).PutAsJsonAsync($"/v1/member-invitations/{invitationId}", new { email_address = recipientEmail, built_in_role = BuiltInRbac.ComplianceManagementRole }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, invited.StatusCode);
            await inbox.Completion;
            var message = Assert.Single(inbox.CompletedMessages);
            Assert.Equal(1, inbox.StartTlsRequests);
            Assert.Equal("MAIL FROM:<sender@example.com>", message.Sender);
            Assert.Equal($"RCPT TO:<{recipientEmail}>", message.Recipient);
            var deliveredTenantId = Uuid.Parse(ReadDeliveredValue(message.Body, "organization "),
                CultureInfo.InvariantCulture);
            var deliveredCode = ReadDeliveredValue(message.Body, "Your invitation code is ");
            Assert.Equal(tenantId, deliveredTenantId);
            _ = await WaitForJourneyInvitationAsync(administrator, tenantId, recipientEmail, "pending");

            using var wrongIdentity = factory.CreateClient();
            var wrongEmail = $"delivered-wrong-{Guid.NewGuid():N}@example.com";
            var wrongUserId = await TenantInvitationTestSupport.LoginAsync(wrongIdentity, wrongEmail);
            await TenantInvitationTestSupport.VerifyEmailAsync(factory, wrongIdentity, wrongUserId, wrongEmail);
            using var wrongIdentityAcceptance = await wrongIdentity.ForTenant(deliveredTenantId).PutAsJsonAsync($"/v1/invitations/{invitationId}/acceptance", new { email_address = recipientEmail, token = deliveredCode }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Forbidden, wrongIdentityAcceptance.StatusCode);
            _ = await WaitForJourneyInvitationAsync(administrator, tenantId, recipientEmail, "pending");
            await AssertJourneyNonmemberAsync(factory, tenantId, wrongUserId);

            using var recipient = factory.CreateClient();
            var recipientUserId = await TenantInvitationTestSupport.LoginAsync(recipient, recipientEmail);
            await TenantInvitationTestSupport.VerifyEmailAsync(factory, recipient, recipientUserId, recipientEmail);
            using var wrongOrganizationAcceptance = await recipient.ForTenant(otherTenantId).PutAsJsonAsync($"/v1/invitations/{invitationId}/acceptance", new { email_address = recipientEmail, token = deliveredCode }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, wrongOrganizationAcceptance.StatusCode);
            await AssertJourneyNonmemberAsync(factory, otherTenantId, recipientUserId);
            await AssertTenantDiscoveryAsync(recipient, otherTenantId, otherRegistration.Slug, false);
            using var accepted = await recipient.ForTenant(deliveredTenantId).PutAsJsonAsync($"/v1/invitations/{invitationId}/acceptance", new { email_address = recipientEmail, token = deliveredCode }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
            var teamId = BuiltInRbac.PowerUsersTeamId(tenantId);
            await WaitForMemberAccessReadyAsync(factory, recipient.ForTenant(tenantId), tenantId, recipientUserId, teamId,
                RbacPermissions.TenantAccess, $"/v1/teams/{teamId}");
            _ = await WaitForAcceptedInvitationReadyAsync(factory, administrator, tenantId,
                recipientEmail, recipientUserId);
            await AssertTenantDiscoveryAsync(recipient, tenantId, registration.Slug, true);

            // Permissions come only from teams, so a member on no team reaches no control.
            var memberId = RbacIds.Member(tenantId, Uuid.Parse(recipientUserId, CultureInfo.InvariantCulture));
            using var removed = await MembershipRequests.RemoveTeamMemberAsync(factory.Services, administrator, tenantId,
                teamId, memberId);
            Assert.Equal(HttpStatusCode.OK, removed.StatusCode);
            var assignmentsBeforeDenial = await ReadJourneyEventsAsync(factory, tenantId, "rbac-team-members");
            Assert.Equal(3, assignmentsBeforeDenial.Count);
            using var deniedRead = await recipient.ForTenant(tenantId).GetAsync($"/v1/controls/{controlId}/draft?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
            using var deniedWrite = await recipient.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/draft", new { program_id = programId, command_id = Uuid.CreateVersion4(), expected_revision = 1, content = JourneyContentRequest(changedContent) }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Forbidden, deniedRead.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, deniedWrite.StatusCode);
            var afterDeniedWrite = await WaitForJourneyDraftAsync(administrator.ForTenant(tenantId), $"/v1/controls/{controlId}/draft?program_id={programId}", 1);
            Assert.Equal(originalDraft.GetProperty("content").GetRawText(),
                afterDeniedWrite.GetProperty("content").GetRawText());
            Assert.Equal(sourceBeforeInvitation.Select(ev => ev.Metadata.EventId),
                (await ReadJourneyEventsAsync(factory, tenantId, "controls")).Select(ev => ev.Metadata.EventId));
            Assert.Equal(assignmentsBeforeDenial.Select(ev => ev.Metadata.EventId),
                (await ReadJourneyEventsAsync(factory, tenantId, "rbac-team-members")).Select(ev => ev.Metadata.EventId));

            await TeamAuthorityE2ESupport.WaitForPowerUsersTeamRoleAsync(administrator, tenantId);
            using var assigned = await MembershipRequests.AssignTeamMemberAsync(factory.Services, administrator, tenantId,
                teamId, memberId);
            Assert.Equal(HttpStatusCode.OK, assigned.StatusCode);
            await WaitForMemberAccessReadyAsync(factory, recipient.ForTenant(tenantId), tenantId, recipientUserId, teamId,
                RbacPermissions.ProgramManage, $"/v1/controls/{controlId}/draft?program_id={programId}");
            var grantedRead = await WaitForJourneyDraftAsync(recipient.ForTenant(tenantId), $"/v1/controls/{controlId}/draft?program_id={programId}", 1);
            Assert.Equal(originalDraft.GetProperty("content").GetRawText(),
                grantedRead.GetProperty("content").GetRawText());
            using var revised = await recipient.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/draft", new { program_id = programId, command_id = Uuid.CreateVersion4(), expected_revision = 1, content = JourneyContentRequest(changedContent) }, cancellationToken: TestContext.Current.CancellationToken);

            // Assert
            Assert.Equal(HttpStatusCode.OK, revised.StatusCode);
            var revisedDraft = await WaitForJourneyDraftAsync(recipient.ForTenant(tenantId), $"/v1/controls/{controlId}/draft?program_id={programId}", 2);
            Assert.Equal(2, revisedDraft.GetProperty("revision").GetInt32());
            AssertJourneyContent(changedContent, revisedDraft.GetProperty("content"));
            var controlEvents = await ReadJourneyEventsAsync(factory, tenantId, "controls");
            Assert.Equal(2, controlEvents.Count);
            Assert.IsType<ControlDraftCreated>(controlEvents[0]);
            var revision = Assert.IsType<ControlDraftRevised>(controlEvents[1]);
            Assert.Equal(tenantId, revision.TenantId);
            Assert.Equal(programId, revision.ProgramId);
            Assert.Equal(Uuid.Parse(controlId, CultureInfo.InvariantCulture), revision.ControlId);
            Assert.Equal(2, revision.Revision);
            await using var contentScope = factory.Services.CreateAsyncScope();
            var frozenContent = await ControlFactContent.ReadDraftAsync(
                contentScope.ServiceProvider.GetRequiredService<IImmutableContentStore>(), revision, CancellationToken.None);
            Assert.Equivalent(changedContent, frozenContent, strict: true);
            Assert.Equal(memberId, revision.ActorMemberId);
            Assert.Equal("member", revision.Actor.Kind);
            Assert.Equal(memberId.ToString(), revision.Actor.Id);
            Assert.NotEmpty(revision.Actor.Display);
            Assert.Equal(recipientUserId, revision.Metadata.Actor?.Subject);
            Assert.Equal(4, (await ReadJourneyEventsAsync(factory, tenantId, "rbac-team-members")).Count);
            await AssertJourneyNonmemberAsync(factory, otherTenantId, recipientUserId);
        }
        finally
        {
#pragma warning disable SYSLIB0014
            ServicePointManager.ServerCertificateValidationCallback = previousValidation;
#pragma warning restore SYSLIB0014
        }
    }

    [Fact]
    public async Task ShouldSuspendAndReinstateMemberGivenAdministratorAndIndependentLifecycleHistory()
    {
        // Arrange
        await using var factory = E2EAppFactory.Create(broker)
            .WithWebHostBuilder(host => host.ConfigureTestServices(services =>
                services.AddSingleton(new PlatformOperatorAuthority([Uuid.CreateVersion4()]))));
        using var administratorClient = factory.CreateClient();
        var administratorEmail = $"administrator-{Guid.NewGuid():N}@example.com";
        var administratorId = await TenantInvitationTestSupport.LoginAsync(administratorClient, administratorEmail);
        await TenantInvitationTestSupport.VerifyEmailAsync(factory, administratorClient, administratorId, administratorEmail);
        using var registrationResponse = await administratorClient.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
        {
            name = "Member lifecycle E2E",
            slug = $"member-life-{Guid.NewGuid():N}"[..24],
            legal_name = "Member Lifecycle LLC",
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, registrationResponse.StatusCode);
        var registration = await registrationResponse.Content.ReadFromJsonAsync<TenantRegistrationDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.NotNull(registration);
        var tenantId = Uuid.Parse(registration.TenantId, CultureInfo.InvariantCulture);
        await WaitForMemberAccessReadyAsync(factory, administratorClient.ForTenant(tenantId), tenantId,
            administratorId, BuiltInRbac.AdministratorsTeamId(tenantId),
            RbacPermissions.TenantRbacManage,
            $"/v1/members/{administratorId}");

        var memberEmail = $"member-{Guid.NewGuid():N}@example.com";
        var memberInvitationId = Uuid.CreateVersion4();
        using var invitedMember = await administratorClient.ForTenant(tenantId).PutAsJsonAsync($"/v1/member-invitations/{memberInvitationId}", new { email_address = memberEmail, built_in_role = BuiltInRbac.ComplianceParticipationRole }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, invitedMember.StatusCode);
        var memberToken = await WaitForInvitationDeliveryReadyAsync(factory, tenantId, memberEmail);

        using var memberClient = factory.CreateClient();
        var memberUserId = await TenantInvitationTestSupport.LoginAsync(memberClient, memberEmail);
        await TenantInvitationTestSupport.VerifyEmailAsync(factory, memberClient, memberUserId, memberEmail);
        using var acceptedMember = await memberClient.ForTenant(tenantId).PutAsJsonAsync($"/v1/invitations/{memberInvitationId}/acceptance", new { email_address = memberEmail, token = memberToken }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, acceptedMember.StatusCode);

        var standardUsersTeamId = BuiltInRbac.StandardUsersTeamId(tenantId);
        await WaitForMemberAccessReadyAsync(factory, memberClient.ForTenant(tenantId), tenantId,
            memberUserId, standardUsersTeamId, RbacPermissions.TenantAccess, $"/v1/teams/{standardUsersTeamId}");
        var acceptedInvitationPath = await WaitForAcceptedInvitationReadyAsync(factory,
            administratorClient, tenantId, memberEmail, memberUserId);
        await AssertTenantDiscoveryAsync(memberClient, tenantId, registration.Slug, true);
        await using var memberMcp = await McpScenario.ConnectAsync(memberClient,
            new Uri(memberClient.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);
        var teamArguments = new Dictionary<string, object?>
        {
            ["tenant_id"] = tenantId.ToString(),
            ["team_id"] = standardUsersTeamId.ToString(),
        };
        _ = await memberMcp.When("bdgrz.rbac.team.get", teamArguments, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();

        var boundaryId = Uuid.CreateVersion4();
        var boundaryVersionId = Uuid.CreateVersion5(boundaryId, "draft-1");
        var boundary = new BoundaryRules(tenantId, boundaryId);
        Assert.True(boundary.Create(Uuid.CreateVersion4(), boundaryVersionId,
            new BoundaryContent("Member responsibility", "readiness", ["security"], []),
            Uuid.Parse(administratorId, CultureInfo.InvariantCulture), "Administrator",
            DateTimeOffset.UtcNow).IsSuccess);
        using (var scope = factory.Services.CreateScope())
            await BoundarySeeds.AppendAsync(scope.ServiceProvider.GetRequiredService<IAggregateReader>(), scope.ServiceProvider.GetRequiredService<IAggregateWriter>(), scope.ServiceProvider.GetRequiredService<IImmutableContentStore>(), boundary, TestContext.Current.CancellationToken);
        using var assignedResponsibility = await administratorClient.ForTenant(tenantId).PutAsJsonAsync($"/v1/responsibilities/{Guid.NewGuid()}", new
        {
            member_user_id = memberUserId,
            type = "control_owner",
            record_type = "boundary",
            record_id = boundaryId,
            version_id = boundaryVersionId,
            scope_revision = 1,
            effective_from = DateTimeOffset.UtcNow.AddMinutes(-1),
            effective_until = (DateTimeOffset?)null,
            separation_of_duties_waiver_ids = Array.Empty<string>(),
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, assignedResponsibility.StatusCode);
        var openAssignments = await MemberResponsibilityReadiness.WaitForAsync(
            factory.Services, administratorClient.ForTenant(tenantId), tenantId, boundaryId, boundaryVersionId,
            RbacIds.Member(tenantId, Uuid.Parse(memberUserId, CultureInfo.InvariantCulture)),
            $"/v1/members/{memberUserId}/responsibilities");
        var assignmentId = openAssignments[0].GetProperty("assignment_id").GetString();
        Assert.NotNull(assignmentId);

        // Act
        using var selfSuspension = await MembershipRequests.SuspendAsync(factory.Services, administratorClient, tenantId,
            Uuid.Parse(administratorId, CultureInfo.InvariantCulture), "Self suspension must be rejected.");
        Assert.Equal(HttpStatusCode.Conflict, selfSuspension.StatusCode);
        using var suspended = await MembershipRequests.SuspendAsync(factory.Services, administratorClient, tenantId,
            Uuid.Parse(memberUserId, CultureInfo.InvariantCulture), "Access review is overdue.");

        // Assert
        Assert.Equal(HttpStatusCode.OK, suspended.StatusCode);
        var membership = await WaitForMemberLifecycleReadyAsync(factory, administratorClient.ForTenant(tenantId),
            memberClient, tenantId, memberUserId, $"/v1/teams/{standardUsersTeamId}", true,
            "Access review is overdue.");
        using (var invitationStatus = await administratorClient.ForTenant(tenantId).GetAsync(acceptedInvitationPath, Xunit.TestContext.Current.CancellationToken))
        {
            Assert.Equal(HttpStatusCode.OK, invitationStatus.StatusCode);
            var page = await invitationStatus.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            Assert.Equal("active", Assert.Single(page.GetProperty("items").EnumerateArray())
                .GetProperty("status").GetString());
        }
        await AssertTenantDiscoveryAsync(memberClient, tenantId, registration.Slug, false);
        Assert.Equal("Access review is overdue.", membership.SuspensionReason);
        Assert.Equal(RbacIds.Member(tenantId, Uuid.Parse(administratorId, CultureInfo.InvariantCulture)),
            membership.SuspendedByMemberId);
        _ = await memberMcp.When("bdgrz.rbac.team.get", teamArguments, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
        using var orphanedWork = await administratorClient.ForTenant(tenantId).GetAsync($"/v1/members/{memberUserId}/responsibilities", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, orphanedWork.StatusCode);
        var orphanedAssignments = await orphanedWork.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(assignmentId, Assert.Single(orphanedAssignments.EnumerateArray())
            .GetProperty("assignment_id").GetString());
        await using (var readMcp = await McpScenario.ConnectAsync(administratorClient,
                         new Uri(administratorClient.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
        {
            _ = await readMcp.When("bdgrz.member.responsibilities.list",
                new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantId.ToString(),
                    ["user_id"] = memberUserId,
                }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
        }

        using var reinstated = await MembershipRequests.ReinstateAsync(factory.Services, administratorClient, tenantId,
            Uuid.Parse(memberUserId, CultureInfo.InvariantCulture));
        Assert.Equal(HttpStatusCode.OK, reinstated.StatusCode);
        var reinstatedMembership = await WaitForMemberLifecycleReadyAsync(factory,
            administratorClient.ForTenant(tenantId), memberClient, tenantId, memberUserId, $"/v1/teams/{standardUsersTeamId}", false);
        await AssertTenantDiscoveryAsync(memberClient, tenantId, registration.Slug, true);
        _ = await memberMcp.When("bdgrz.rbac.team.get", teamArguments, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
        Assert.NotNull(reinstatedMembership.ReinstatedAt);
        Assert.Equal(RbacIds.Member(tenantId, Uuid.Parse(administratorId, CultureInfo.InvariantCulture)),
            reinstatedMembership.ReinstatedByMemberId);

        // Run the same lifecycle through MCP, with the member still using HTTP and MCP to
        // prove that both surfaces consult the current authorization state.
        await using var administratorMcp = await McpScenario.ConnectAsync(administratorClient,
            new Uri(administratorClient.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);
        var memberArguments = new Dictionary<string, object?>
        {
            ["tenant_id"] = tenantId.ToString(),
            ["user_id"] = memberUserId,
        };
        var memberId = RbacIds.Member(tenantId, Uuid.Parse(memberUserId, CultureInfo.InvariantCulture));
        var activeMember = await MembershipRequests.ReadAsync(factory.Services, tenantId, memberId);
        _ = await administratorMcp.When("bdgrz.tenant.member.suspend",
            new Dictionary<string, object?>(memberArguments)
            {
                ["command_id"] = Uuid.CreateVersion4(),
                ["member_episode_id"] = activeMember.EpisodeId,
                ["expected_member_revision"] = activeMember.Revision,
                ["reason"] = "MCP access review is overdue.",
            }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
        _ = await WaitForMemberLifecycleReadyAsync(factory, administratorClient.ForTenant(tenantId), memberClient,
            tenantId, memberUserId, $"/v1/teams/{standardUsersTeamId}", true, "MCP access review is overdue.");
        _ = await memberMcp.When("bdgrz.rbac.team.get", teamArguments, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
        _ = await administratorMcp.When("bdgrz.tenant.member.get", memberArguments, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
        var suspendedMember = await MembershipRequests.ReadAsync(factory.Services, tenantId, memberId);
        _ = await administratorMcp.When("bdgrz.tenant.member.reinstate",
            new Dictionary<string, object?>(memberArguments)
            {
                ["command_id"] = Uuid.CreateVersion4(),
                ["member_episode_id"] = suspendedMember.EpisodeId,
                ["expected_member_revision"] = suspendedMember.Revision,
            }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
        _ = await WaitForMemberLifecycleReadyAsync(factory, administratorClient.ForTenant(tenantId), memberClient,
            tenantId, memberUserId, $"/v1/teams/{standardUsersTeamId}", false);
        _ = await memberMcp.When("bdgrz.rbac.team.get", teamArguments, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();

        // The current member view shows the latest transition; the event stream retains
        // both attributed cycles for audit and replay.
        var lifecycleEvents = new List<DomainEvent>();
        using (var scope = factory.Services.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IEventStore>();
            await foreach (var record in store.ReadAsync(new Member(tenantId,
                               Uuid.Parse(memberUserId, CultureInfo.InvariantCulture)).Stream, 0,
                               CancellationToken.None))
            {
                if (record.Event is MemberSuspended or MemberReinstated)
                    lifecycleEvents.Add(record.Event);
            }
        }
        Assert.Collection(lifecycleEvents,
            first =>
            {
                var transition = Assert.IsType<MemberSuspended>(first);
                Assert.Equal("Access review is overdue.", transition.Reason);
                Assert.Equal(RbacIds.Member(tenantId,
                    Uuid.Parse(administratorId, CultureInfo.InvariantCulture)),
                    transition.SuspendedByMemberId);
            },
            second => Assert.IsType<MemberReinstated>(second),
            third =>
            {
                var transition = Assert.IsType<MemberSuspended>(third);
                Assert.Equal("MCP access review is overdue.", transition.Reason);
            },
            fourth => Assert.IsType<MemberReinstated>(fourth));
    }

    [Fact]
    public async Task ShouldGrantTenantAccessGivenVerifiedAcceptedAdministratorInvitation()
    {
        // Arrange
        var activationLag = new TransientTenantAccessPermissionLag();
        await using var factory = E2EAppFactory.Create(broker)
            .WithWebHostBuilder(host => host.ConfigureTestServices(services =>
                TransientTenantAccessPermissionTestRegistration.Install(services, activationLag)));
        using var operatorClient = factory.CreateClient();
        using var administratorClient = factory.CreateClient();
        var operatorEmail = $"operator-{Guid.NewGuid():N}@example.com";
        var administratorEmail = $"admin-{Guid.NewGuid():N}@example.com";
        await TenantInvitationTestSupport.LoginAsync(operatorClient, operatorEmail);

        // Act
        using var registered = await operatorClient.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
        {
            name = "Invitation E2E",
            slug = $"invite-{Guid.NewGuid():N}"[..24],
            legal_name = "Invitation E2E Legal LLC",
            first_administrator_email = administratorEmail,
        }, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        var registration = await registered.Content.ReadFromJsonAsync<TenantRegistrationDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.NotNull(registration);
        var tenantId = Uuid.Parse(registration.TenantId, CultureInfo.InvariantCulture);
        var administratorsTeamId = BuiltInRbac.AdministratorsTeamId(tenantId);
        using var operatorDenied = await operatorClient.ForTenant(tenantId).GetAsync($"/v1/teams/{administratorsTeamId}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, operatorDenied.StatusCode);

        var invitationDelivery = factory.Services.GetRequiredService<MockTenantInvitationDelivery>();
        string? invitationToken = null;
        var deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (DateTimeOffset.UtcNow < deadline &&
               !invitationDelivery.TryGetLatest(tenantId, administratorEmail, out invitationToken))
            await Task.Delay(250, TestContext.Current.CancellationToken);
        Assert.NotNull(invitationToken);

        var administratorId = await TenantInvitationTestSupport.LoginAsync(administratorClient, administratorEmail);
        activationLag.TargetUser(administratorId);
        var administratorInvitationId = TenantInvitationIds.FirstAdministratorOf(tenantId);
        using var unverified = await administratorClient.ForTenant(tenantId).PutAsJsonAsync($"/v1/invitations/{administratorInvitationId}/acceptance", new { email_address = administratorEmail, token = invitationToken }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, unverified.StatusCode);
        await TenantInvitationTestSupport.VerifyEmailAsync(factory, administratorClient, administratorId, administratorEmail);

        using var invalid = await administratorClient.ForTenant(tenantId).PutAsJsonAsync($"/v1/invitations/{administratorInvitationId}/acceptance", new { email_address = administratorEmail, token = "wrong-token" }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var accepted = await administratorClient.ForTenant(tenantId).PutAsJsonAsync($"/v1/invitations/{administratorInvitationId}/acceptance", new { email_address = administratorEmail, token = invitationToken }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);

        using var activationDeadline = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        await activationLag.WaitForFirstFailureAsync(activationDeadline.Token);
        using (var deniedDuringLag = await administratorClient.ForTenant(tenantId).GetAsync($"/v1/teams/{administratorsTeamId}", Xunit.TestContext.Current.CancellationToken))
            Assert.Equal(HttpStatusCode.Forbidden, deniedDuringLag.StatusCode);
        Assert.True(activationLag.FailureCount >= 1);
        activationLag.Release();

        deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        var access = HttpStatusCode.Forbidden;
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await administratorClient.ForTenant(tenantId).GetAsync($"/v1/teams/{administratorsTeamId}", Xunit.TestContext.Current.CancellationToken);
            access = response.StatusCode;
            if (access == HttpStatusCode.OK)
                break;
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.Equal(HttpStatusCode.OK, access);

        using var administratorTenant = await administratorClient.GetAsync($"/v1/tenants/{tenantId}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, administratorTenant.StatusCode);
        using var otherTenant = await administratorClient.GetAsync($"/v1/tenants/{Uuid.CreateVersion4()}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, otherTenant.StatusCode);

        using var tenantResponse = await operatorClient.GetAsync($"/v1/tenants/{tenantId}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, tenantResponse.StatusCode);
        var tenant = await tenantResponse.Content.ReadFromJsonAsync<TenantDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.Equal("Invitation E2E Legal LLC", tenant?.LegalName);
        Assert.Equal("active", tenant?.Status);

        var staffEmail = $"staff-{Guid.NewGuid():N}@example.com";
        var staffInvitationId = Uuid.CreateVersion4();
        using var invitedStaff = await operatorClient.ForTenant(tenantId).PutAsJsonAsync($"/v1/invitations/{staffInvitationId}", new { email_address = staffEmail, affiliation = "firm_staff", administrator = false }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, invitedStaff.StatusCode);
        string? staffToken = null;
        deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (DateTimeOffset.UtcNow < deadline &&
               !invitationDelivery.TryGetLatest(tenantId, staffEmail, out staffToken))
            await Task.Delay(250, TestContext.Current.CancellationToken);
        Assert.NotNull(staffToken);

        using var staffClient = factory.CreateClient();
        var staffId = await TenantInvitationTestSupport.LoginAsync(staffClient, staffEmail);
        await TenantInvitationTestSupport.VerifyEmailAsync(factory, staffClient, staffId, staffEmail);
        using var acceptedStaff = await staffClient.ForTenant(tenantId).PutAsJsonAsync($"/v1/invitations/{staffInvitationId}/acceptance", new { email_address = staffEmail, token = staffToken }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, acceptedStaff.StatusCode);

        TenantMemberListDocument? members = null;
        deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await operatorClient.ForTenant(tenantId).GetAsync("/v1/members", Xunit.TestContext.Current.CancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                members = await response.Content.ReadFromJsonAsync<TenantMemberListDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                if (members?.Items.Count == 2)
                    break;
            }
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.NotNull(members);
        Assert.Equal(2, members.Items.Count);
        Assert.Contains(members.Items, item => item.UserId == staffId && item.Affiliation == "firm_staff");
        Assert.Contains(members.Items, item => item.UserId == administratorId &&
            item.Affiliation == "client_personnel");
        using var staffDenied = await staffClient.ForTenant(tenantId).GetAsync($"/v1/teams/{administratorsTeamId}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, staffDenied.StatusCode);

        // A historical or accidental team grant must not become standing client access.
        var staffMemberId = RbacIds.Member(tenantId,
            Uuid.Parse(staffId, CultureInfo.InvariantCulture));
        Uuid staffEpisodeId;
        await using (var episodeScope = factory.Services.CreateAsyncScope())
            staffEpisodeId = (await episodeScope.ServiceProvider.GetRequiredService<IAggregateReader>()
                .HydrateAsync(Member.ForVerification(tenantId, staffMemberId), TestContext.Current.CancellationToken)).MembershipEpisodeId;
        using var assignedStaff = await administratorClient.ForTenant(tenantId).PutAsJsonAsync($"/v1/teams/{administratorsTeamId}/members/{staffMemberId}", new
        {
            member_episode_id = staffEpisodeId,
            expected_assignment_revision = 0,
            expected_assignment_generation = 0,
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, assignedStaff.StatusCode);
        var projectedAssignment = false;
        deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await administratorClient.ForTenant(tenantId).GetAsync($"/v1/teams/{administratorsTeamId}/members", Xunit.TestContext.Current.CancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                using var membersDocument = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken), cancellationToken: TestContext.Current.CancellationToken);
                projectedAssignment = membersDocument.RootElement.GetProperty("items")
                    .EnumerateArray().Any(member => member.GetProperty("member_id").GetString() ==
                        staffMemberId.ToString());
                if (projectedAssignment)
                    break;
            }
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.True(projectedAssignment);
        using var staffAccessResponse = await administratorClient.ForTenant(tenantId).GetAsync($"/v1/members/{staffId}/access", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, staffAccessResponse.StatusCode);
        using var accessDocument = await JsonDocument.ParseAsync(await staffAccessResponse.Content.ReadAsStreamAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Empty(accessDocument.RootElement.GetProperty("effective_permissions").EnumerateArray());
        using var staffStillDenied = await staffClient.ForTenant(tenantId).GetAsync($"/v1/teams/{administratorsTeamId}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, staffStillDenied.StatusCode);
        using var staffProgramDenied = await staffClient.ForTenant(tenantId).GetAsync("/v1/programs", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, staffProgramDenied.StatusCode);
        await using (var mcp = await McpScenario.ConnectAsync(staffClient,
                         new Uri(staffClient.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
            _ = await mcp.When("bdgrz.program.list", new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId.ToString(),
            }, Xunit.TestContext.Current.CancellationToken).ExpectFailure();

        var newSlug = $"renamed-{Guid.NewGuid():N}"[..24];
        using var current = await operatorClient.GetAsync($"/v1/tenants/{tenantId}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, current.StatusCode);
        var revision = (await current.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(cancellationToken: Xunit.TestContext.Current.CancellationToken))
            .GetProperty("revision").GetInt64();
        using var changed = await operatorClient.ForTenant(tenantId).PutAsJsonAsync($"/v1/slug-changes/{Guid.NewGuid()}", new { slug = newSlug, expected_revision = revision }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        TenantSlugResolutionDocument? oldLink = null;
        deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await administratorClient.GetAsync($"/v1/my/tenant?slug={registration.Slug}", Xunit.TestContext.Current.CancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                oldLink = await response.Content.ReadFromJsonAsync<TenantSlugResolutionDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                if (oldLink?.CurrentSlug == newSlug && oldLink.Redirect)
                    break;
            }
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.NotNull(oldLink);
        Assert.Equal(newSlug, oldLink?.CurrentSlug);
        Assert.True(oldLink?.Redirect);
        using var unknown = await administratorClient.GetAsync("/v1/my/tenant?slug=unknown-client", Xunit.TestContext.Current.CancellationToken);
        using var forbiddenSlug = await operatorClient.GetAsync($"/v1/my/tenant?slug={registration.Slug}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, forbiddenSlug.StatusCode);
        using var reuse = await operatorClient.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new { name = "Reuse", slug = registration.Slug }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, reuse.StatusCode);
    }

    static async Task<TenantRegistrationDocument> RegisterJourneyTenantAsync(HttpClient administrator,
        string name)
    {
        using var response = await administrator.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}",
            new { name, slug = $"delivered-{Guid.NewGuid():N}"[..24] });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var registration = await response.Content.ReadFromJsonAsync<TenantRegistrationDocument>();
        Assert.NotNull(registration);
        return registration;
    }

    static async Task<Uuid> CreateJourneyProgramAsync(HttpClient administrator, Uuid tenantId)
    {
        await TeamAuthorityE2ESupport.WaitForFounderAdministrationAsync(administrator, tenantId);
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await administrator.ForTenant(tenantId).PutAsJsonAsync($"/v1/programs/{Uuid.CreateVersion4()}", new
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
                return Uuid.Parse((await response.Content.ReadFromJsonAsync<JsonElement>())
                    .GetProperty("program_id").GetString()!, CultureInfo.InvariantCulture);
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                await response.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }
        throw new TimeoutException("The founder's explicit grant did not authorize program creation.");
    }

    static ControlDraftContent JourneyControlContent(string title) => new(title,
        "Ensure access is reviewed", "People with privileged access are reviewed.",
        "The security lead reviews the access listing.", ["Review record", "Access listing"], Applicability: []);

    static object JourneyContentRequest(ControlDraftContent content) => new
    {
        title = content.Title,
        objective = content.Objective,
        description = content.Description,
        implementation_narrative = content.ImplementationNarrative,
        expected_evidence_descriptions = content.ExpectedEvidenceDescriptions,
    };

    static void AssertJourneyContent(ControlDraftContent expected, JsonElement actual)
    {
        Assert.Equal(expected.Title, actual.GetProperty("title").GetString());
        Assert.Equal(expected.Objective, actual.GetProperty("objective").GetString());
        Assert.Equal(expected.Description, actual.GetProperty("description").GetString());
        Assert.Equal(expected.ImplementationNarrative, actual.GetProperty("implementation_narrative").GetString());
        Assert.Equal(expected.ExpectedEvidenceDescriptions, actual.GetProperty("expected_evidence_descriptions")
            .EnumerateArray().Select(value => value.GetString()));
    }

    static async Task<JsonElement> WaitForJourneyDraftAsync(TenantHttpClient client, string path, int revision)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync($"{path}{(path.Contains('?') ? '&' : '?')}minimum_revision={revision}");
            if (response.StatusCode == HttpStatusCode.OK)
            {
                var draft = await response.Content.ReadFromJsonAsync<JsonElement>();
                Assert.Equal(revision, draft.GetProperty("revision").GetInt32());
                return draft;
            }
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            await Task.Delay(250);
        }
        throw new TimeoutException("The delivered-invitation journey's control draft did not project.");
    }

    static string ReadDeliveredValue(string body, string prefix)
    {
        Assert.Contains(prefix, body, StringComparison.Ordinal);
        var start = body.IndexOf(prefix, StringComparison.Ordinal) + prefix.Length;
        var end = body.IndexOf('.', start);
        Assert.True(end > start);
        return body[start..end];
    }

    static async Task<JsonElement> WaitForJourneyInvitationAsync(HttpClient administrator, Uuid tenantId,
        string emailAddress, string status)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await administrator.ForTenant(tenantId).GetAsync($"/v1/member-invitations?email_address={Uri.EscapeDataString(emailAddress)}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var page = await response.Content.ReadFromJsonAsync<JsonElement>();
            var items = page.GetProperty("items").EnumerateArray().ToArray();
            if (items.Length == 1 && items[0].GetProperty("status").GetString() == status &&
                items[0].GetProperty("delivery_status").GetString() == "delivered")
            {
                Assert.Equal(BuiltInRbac.ComplianceManagementRole, items[0].GetProperty("built_in_role").GetString());
                return items[0];
            }
            await Task.Delay(250);
        }
        throw new TimeoutException($"The delivered invitation did not project status {status}.");
    }

    static async Task AssertJourneyNonmemberAsync(WebApplicationFactory<Program> factory, Uuid tenantId,
        string userId)
    {
        var parsedUserId = Uuid.Parse(userId, CultureInfo.InvariantCulture);
        await using var scope = factory.Services.CreateAsyncScope();
        var source = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new Member(tenantId, parsedUserId));
        Assert.False(source.IsRegistered);
        Assert.Null(await scope.ServiceProvider.GetRequiredService<ITenantMembershipDirectoryReader>()
            .GetAsync(tenantId.ToString(), parsedUserId));
    }

    static async Task<List<DomainEvent>> ReadJourneyEventsAsync(WebApplicationFactory<Program> factory,
        Uuid tenantId, string area)
    {
        var events = new List<DomainEvent>();
        await using var scope = factory.Services.CreateAsyncScope();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await foreach (var record in scope.ServiceProvider.GetRequiredService<IEventStore>().ReadAsync(
                           EventStreamPattern.ForPattern(tenantId.ToString(), area), EventCursor.Start, timeout.Token))
            events.Add(record.Event);
        return events;
    }

    static async Task<string> WaitForAcceptedInvitationReadyAsync(
        WebApplicationFactory<Program> factory, HttpClient administrator, Uuid tenantId,
        string emailAddress, string memberUserId)
    {
        var userId = Uuid.Parse(memberUserId, CultureInfo.InvariantCulture);
        var path = $"/v1/member-invitations?email_address={Uri.EscapeDataString(emailAddress)}";
        var checkpoint = new CheckpointIdentity("TenantInvitationDirectory",
            EventStreamPattern.ForPattern(tenantId.ToString(), "tenant-invitations"));
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        var sourceAccepted = false;
        var projectedAccepted = false;
        var workerCheckpointAdvanced = false;
        var lastHttpStatus = HttpStatusCode.NotFound;
        string? invitationStatus = null;
        while (DateTimeOffset.UtcNow < deadline)
        {
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var services = scope.ServiceProvider;
                var entry = await services.GetRequiredService<ITenantInvitationDirectoryReader>()
                    .GetAsync(tenantId, emailAddress);
                sourceAccepted = entry is not null && (await services.GetRequiredService<IAggregateReader>()
                    .HydrateAsync(new TenantInvitation(tenantId, entry.InvitationId))).IsAccepted;
                projectedAccepted = entry?.AcceptedUserId == userId;
                workerCheckpointAdvanced = await services
                    .GetRequiredService<ITenantInvitationDirectoryProjection>()
                    .LoadCheckpointAsync(checkpoint) != ProjectionCheckpoint.Start;
            }
            using var response = await administrator.ForTenant(tenantId).GetAsync(path);
            lastHttpStatus = response.StatusCode;
            invitationStatus = null;
            if (lastHttpStatus == HttpStatusCode.OK)
            {
                var page = await response.Content.ReadFromJsonAsync<JsonElement>();
                var items = page.GetProperty("items").EnumerateArray().ToArray();
                if (items.Length == 1)
                    invitationStatus = items[0].GetProperty("status").GetString();
            }
            if (sourceAccepted && projectedAccepted && workerCheckpointAdvanced &&
                invitationStatus == "active")
                return path;
            await Task.Delay(250);
        }
        throw new TimeoutException("Accepted member invitation did not become active. " +
            $"sourceAccepted={sourceAccepted}; projectedAccepted={projectedAccepted}; " +
            $"workerCheckpointAdvanced={workerCheckpointAdvanced}; " +
            $"lastHttpStatus={lastHttpStatus}; invitationStatus={invitationStatus}.");
    }

    /// <summary>Reads the id of a mailbox's current invitation from the administrative list.</summary>
    internal static async Task<Uuid> InvitationIdAsync(HttpClient administrator, Uuid tenantId, string emailAddress)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await administrator.ForTenant(tenantId).GetAsync($"/v1/member-invitations?email_address={Uri.EscapeDataString(emailAddress)}");
            if (response.StatusCode == HttpStatusCode.OK)
            {
                var page = await response.Content.ReadFromJsonAsync<JsonElement>();
                var items = page.GetProperty("items").EnumerateArray().ToArray();
                if (items.Length == 1)
                    return Uuid.Parse(items[0].GetProperty("invitation_id").GetString()!, CultureInfo.InvariantCulture);
            }

            await Task.Delay(250);
        }

        throw new TimeoutException("The invitation did not appear in the administrative list.");
    }

    internal static async Task<string> WaitForInvitationDeliveryReadyAsync(
        WebApplicationFactory<Program> factory, Uuid tenantId, string emailAddress)
    {
        var checkpoint = new CheckpointIdentity("TenantInvitationDirectory",
            EventStreamPattern.ForPattern(tenantId.ToString(), "tenant-invitations"));
        var delivery = factory.Services.GetRequiredService<MockTenantInvitationDelivery>();
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        var sourceEventRecorded = false;
        var directoryWorkerAdvanced = false;
        var deliveryStatus = "unknown";
        string? token = null;
        while (DateTimeOffset.UtcNow < deadline)
        {
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var services = scope.ServiceProvider;
                var entry = await services.GetRequiredService<ITenantInvitationDirectoryReader>()
                    .GetAsync(tenantId, emailAddress);
                sourceEventRecorded = entry is not null;
                var record = entry is null
                    ? null
                    : await services.GetRequiredService<ITenantInvitationDeliveryStore>()
                        .ReadAsync(tenantId, entry.InvitationId);
                deliveryStatus = record?.Status ?? "unknown";
                directoryWorkerAdvanced = await services
                    .GetRequiredService<ITenantInvitationDirectoryProjection>()
                    .LoadCheckpointAsync(checkpoint) != ProjectionCheckpoint.Start;
            }
            if (sourceEventRecorded && directoryWorkerAdvanced && deliveryStatus == "delivered" &&
                delivery.TryGetLatest(tenantId, emailAddress, out token) && token is not null)
                return token;
            await Task.Delay(250);
        }
        throw new TimeoutException("Member invitation delivery did not become ready. " +
            $"sourceEventRecorded={sourceEventRecorded}; " +
            $"directoryWorkerAdvanced={directoryWorkerAdvanced}; " +
            $"deliveryStatus={deliveryStatus}; tokenPresent={token is not null}.");
    }

    static async Task AssertTenantDiscoveryAsync(HttpClient memberClient, Uuid tenantId,
        string slug, bool shouldBeVisible)
    {
        using var list = await memberClient.GetAsync("/v1/tenants/mine");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var page = await list.Content.ReadFromJsonAsync<JsonElement>();
        var tenantIds = page.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("tenant_id").GetString()).ToArray();
        if (shouldBeVisible)
            Assert.Contains(tenantId.ToString(), tenantIds);
        else
            Assert.DoesNotContain(tenantId.ToString(), tenantIds);

        using var resolved = await memberClient.GetAsync($"/v1/my/tenant?slug={slug}");
        Assert.Equal(shouldBeVisible ? HttpStatusCode.OK : HttpStatusCode.NotFound,
            resolved.StatusCode);
        if (shouldBeVisible)
        {
            var tenant = await resolved.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(tenantId.ToString(), tenant.GetProperty("tenant_id").GetString());
        }
    }

    static async Task<MemberLifecycleDocument> WaitForMemberLifecycleReadyAsync(
        WebApplicationFactory<Program> factory, TenantHttpClient administratorClient,
        HttpClient memberClient, Uuid tenantId, string memberUserId, string businessRoute,
        bool suspended, string? suspensionReason = null)
    {
        var userId = Uuid.Parse(memberUserId, CultureInfo.InvariantCulture);
        var memberId = RbacIds.Member(tenantId, userId);
        var membershipCheckpoint = new CheckpointIdentity("TenantMembership",
            EventStreamPattern.ForPattern(tenantId.ToString(), "rbac-members"));
        var permissionCheckpoint = new CheckpointIdentity("PermissionProjection",
            EventStreamPattern.ForPattern(tenantId.ToString()));
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        var sourceSuspended = !suspended;
        var projectedSuspended = !suspended;
        var membershipWorkerAdvanced = false;
        var permissionWorkerAdvanced = false;
        var permissionAllowed = suspended;
        var adminStatus = HttpStatusCode.Forbidden;
        var memberStatus = HttpStatusCode.Forbidden;
        MemberLifecycleDocument? view = null;
        while (DateTimeOffset.UtcNow < deadline)
        {
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var services = scope.ServiceProvider;
                var source = await services.GetRequiredService<IAggregateReader>()
                    .HydrateAsync(new Member(tenantId, userId));
                sourceSuspended = source.IsRegistered && source.IsSuspended;
                var membership = await services.GetRequiredService<ITenantMembershipDirectoryReader>()
                    .GetAsync(tenantId.ToString(), userId);
                projectedSuspended = membership?.IsSuspended ?? !suspended;
                membershipWorkerAdvanced = await services
                    .GetRequiredService<ITenantMembershipDirectoryProjection>()
                    .LoadCheckpointAsync(membershipCheckpoint) != ProjectionCheckpoint.Start;
                permissionWorkerAdvanced = await services
                    .GetRequiredService<IPermissionProjection>()
                    .LoadCheckpointAsync(permissionCheckpoint) != ProjectionCheckpoint.Start;
                permissionAllowed = await services.GetRequiredService<IPermissionAuthorizer>()
                    .IsAllowedAsync(tenantId, userId, memberId, RbacPermissions.TenantAccess);
            }
            using (var response = await administratorClient.GetAsync($"/v1/members/{memberUserId}"))
            {
                adminStatus = response.StatusCode;
                if (adminStatus == HttpStatusCode.OK)
                    view = await response.Content.ReadFromJsonAsync<MemberLifecycleDocument>();
            }
            using (var response = await memberClient.GetAsync(businessRoute))
                memberStatus = response.StatusCode;
            if (sourceSuspended == suspended && projectedSuspended == suspended &&
                membershipWorkerAdvanced && permissionWorkerAdvanced &&
                permissionAllowed == !suspended && adminStatus == HttpStatusCode.OK &&
                memberStatus == (suspended ? HttpStatusCode.NotFound : HttpStatusCode.OK) &&
                view?.IsSuspended == suspended &&
                (suspended ? view.SuspensionReason == suspensionReason : view.ReinstatedAt is not null))
                return view;
            await Task.Delay(250);
        }
        throw new TimeoutException($"Member lifecycle did not project. expectedSuspended={suspended}; " +
            $"sourceSuspended={sourceSuspended}; projectedSuspended={projectedSuspended}; " +
            $"membershipWorkerAdvanced={membershipWorkerAdvanced}; " +
            $"permissionWorkerAdvanced={permissionWorkerAdvanced}; " +
            $"permissionAllowed={permissionAllowed}; adminHttpStatus={adminStatus}; " +
            $"memberHttpStatus={memberStatus}; viewSuspended={view?.IsSuspended}; " +
            $"viewSuspensionReason={view?.SuspensionReason}.");
    }

    internal static async Task WaitForMemberAccessReadyAsync(WebApplicationFactory<Program> factory,
        TenantHttpClient client, Uuid tenantId, string userId, Uuid teamId, string permission,
        string businessRoute)
    {
        var parsedUserId = Uuid.Parse(userId, CultureInfo.InvariantCulture);
        var memberId = RbacIds.Member(tenantId, parsedUserId);
        var membershipCheckpoint = new CheckpointIdentity("TenantMembership",
            EventStreamPattern.ForPattern(tenantId.ToString(), "rbac-members"));
        var permissionCheckpoint = new CheckpointIdentity("PermissionProjection",
            EventStreamPattern.ForPattern(tenantId.ToString()));
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        var tenantActive = false;
        var memberRegistered = false;
        var teamAssigned = false;
        var membershipProjected = false;
        var membershipWorkerAdvanced = false;
        var permissionWorkerAdvanced = false;
        var permissionAllowed = false;
        var routeStatus = HttpStatusCode.Forbidden;
        while (DateTimeOffset.UtcNow < deadline)
        {
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var services = scope.ServiceProvider;
                var aggregates = services.GetRequiredService<IAggregateReader>();
                tenantActive = (await aggregates.HydrateAsync(new Tenant(tenantId))).IsActive;
                memberRegistered = (await aggregates.HydrateAsync(new Member(tenantId, parsedUserId)))
                    .IsRegistered;
                teamAssigned = (await aggregates.HydrateAsync(new TeamMember(tenantId, teamId,
                    memberId))).IsAssigned;
                var membership = await services.GetRequiredService<ITenantMembershipDirectoryReader>()
                    .GetAsync(tenantId.ToString(), parsedUserId);
                membershipProjected = membership is { IsSuspended: false };
                membershipWorkerAdvanced = await services
                    .GetRequiredService<ITenantMembershipDirectoryProjection>()
                    .LoadCheckpointAsync(membershipCheckpoint) != ProjectionCheckpoint.Start;
                permissionWorkerAdvanced = await services
                    .GetRequiredService<IPermissionProjection>()
                    .LoadCheckpointAsync(permissionCheckpoint) != ProjectionCheckpoint.Start;
                permissionAllowed = await services.GetRequiredService<IPermissionAuthorizer>()
                    .IsAllowedAsync(tenantId, parsedUserId, memberId, permission);
            }
            using var response = await client.GetAsync(businessRoute);
            routeStatus = response.StatusCode;
            if (tenantActive && memberRegistered && teamAssigned && membershipProjected &&
                membershipWorkerAdvanced && permissionWorkerAdvanced && permissionAllowed &&
                routeStatus == HttpStatusCode.OK)
                return;
            await Task.Delay(250);
        }

        Assert.Fail($"Member business access did not become ready. tenantActive={tenantActive}; " +
            $"memberRegistered={memberRegistered}; teamAssigned={teamAssigned}; " +
            $"membershipProjected={membershipProjected}; " +
            $"membershipWorkerAdvanced={membershipWorkerAdvanced}; " +
            $"permissionWorkerAdvanced={permissionWorkerAdvanced}; " +
            $"permissionAllowed={permissionAllowed}; lastHttpStatus={routeStatus}; " +
            $"permission={permission}.");
    }

    sealed record TenantRegistrationDocument([property: JsonPropertyName("tenant_id")] string TenantId,
        string Slug);
    sealed record MemberLifecycleDocument(
        [property: JsonPropertyName("is_suspended")] bool IsSuspended,
        [property: JsonPropertyName("suspension_reason")] string? SuspensionReason,
        [property: JsonPropertyName("suspended_by_member_id")] Uuid SuspendedByMemberId,
        [property: JsonPropertyName("reinstated_at")] DateTimeOffset? ReinstatedAt,
        [property: JsonPropertyName("reinstated_by_member_id")] Uuid ReinstatedByMemberId);
    sealed record TenantSlugResolutionDocument(
        [property: JsonPropertyName("current_slug")] string CurrentSlug, bool Redirect);
    sealed record TenantDocument([property: JsonPropertyName("legal_name")] string? LegalName,
        string Status);
    sealed record TenantMemberDocument([property: JsonPropertyName("user_id")] string UserId,
        string Affiliation);
    sealed record TenantMemberListDocument(IReadOnlyList<TenantMemberDocument> Items);
}
