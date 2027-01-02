using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Badger;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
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
using Badger.Features.Controls.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceUse.Handlers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Work.Authorizers;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class ControlDraftE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldPublishImmutablePersonOwnedControlGivenConfiguredPersonalHttpAndActivationGate(
        bool activationEnabled)
    {
        // Arrange
        await using var factory = E2EAppFactory.Create(broker).WithWebHostBuilder(host =>
        {
            host.ConfigureServices(services => services.AddPortia().AddWorkers());
            host.UseSetting("Compliance:Controls:ActivationEnabled", activationEnabled.ToString());
            host.UseSetting("Compliance:Controls:LifecycleEnabled", "true");
        });
        using var author = factory.CreateClient();
        using var reviewer = factory.CreateClient();
        using var approver = factory.CreateClient();
        using var outsider = factory.CreateClient();
        var authorEmail = $"control-publication-author-{Guid.NewGuid():N}@example.com";
        var authorUserId = await TenantInvitationTestSupport.LoginAsync(author, authorEmail);
        await TenantInvitationTestSupport.VerifyEmailAsync(factory, author, authorUserId, authorEmail);
        var (tenantId, programId) = await CreateProgramAsync(author);
        var tenant = Uuid.Parse(tenantId.ToString(), CultureInfo.InvariantCulture);
        await TenantInvitationE2ETests.WaitForMemberAccessReadyAsync(factory, author.ForTenant(tenantId), tenant,
            authorUserId, BuiltInRbac.AdministratorsTeamId(tenant), RbacPermissions.TenantRbacManage,
            $"/v1/members/{authorUserId}");
        var (reviewerUserId, reviewerEmail) = await InvitePersonalMemberAsync(reviewer, "reviewer");
        var (approverUserId, approverEmail) = await InvitePersonalMemberAsync(approver, "approver");
        Assert.NotEqual(authorUserId, reviewerUserId);
        Assert.NotEqual(authorUserId, approverUserId);
        Assert.NotEqual(reviewerUserId, approverUserId);
        await TeamAuthorityE2ESupport.WaitForPowerUsersTeamRoleAsync(author, tenant);
        var outsiderEmail = $"control-publication-outsider-{Guid.NewGuid():N}@example.com";
        var outsiderUserId = await TenantInvitationTestSupport.LoginAsync(outsider, outsiderEmail);
        await TenantInvitationTestSupport.VerifyEmailAsync(factory, outsider, outsiderUserId,
            outsiderEmail);
        var (outsiderTenantId, _) = await CreateProgramAsync(outsider);
        Assert.NotEqual(tenantId, outsiderTenantId);
        using var personResponse = await author.ForTenant(tenantId).PutAsJsonAsync($"/v1/people/{Guid.NewGuid()}", new
        {
            display_name = "Access review owner",
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, personResponse.StatusCode);
        var personId = (await ReadAsync(personResponse)).GetProperty("person_id").GetGuid();
        using var created = await author.ForTenant(tenantId).PutAsJsonAsync("/v1/controls/AC-PUBLICATION-01", new
        {
            program_id = programId,
            content = Content("Review access monthly"),
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var controlId = (await ReadAsync(created)).GetProperty("control_id").GetGuid();
        var original = await WaitForRevisionAsync(author.ForTenant(tenantId), $"/v1/controls/{controlId}/draft?program_id={programId}", 1);
        var versionId = original.GetProperty("draft_version_id").GetGuid();
        Assert.NotEqual(Guid.Empty, versionId);
        using var designated = await author.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/draft-owner-person", new
        {
            command_id = Guid.NewGuid(),
            program_id = programId,
            expected_revision = 1,
            person_id = personId,
            rationale = "The workforce person owns the monthly access review without signing in.",
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, designated.StatusCode);
        var owner = await ReadOkAsync(author.ForTenant(tenantId), $"/v1/controls/{controlId}/draft-owner-person?program_id={programId}");
        Assert.Equal(versionId, owner.GetProperty("draft_version_id").GetGuid());
        Assert.Equal(1, owner.GetProperty("revision").GetInt32());
        Assert.Equal(personId, owner.GetProperty("designation").GetProperty("person_id").GetGuid());
        var designationId = owner.GetProperty("designation").GetProperty("designation_id").GetGuid();
        Assert.NotEqual(Guid.Empty, designationId);
        await TenantInvitationE2ETests.WaitForMemberAccessReadyAsync(factory, reviewer.ForTenant(tenantId), tenant,
            reviewerUserId, BuiltInRbac.PowerUsersTeamId(tenant), RbacPermissions.ProgramManage,
            $"/v1/controls/{controlId}/draft?program_id={programId}");
        await TenantInvitationE2ETests.WaitForMemberAccessReadyAsync(factory, approver.ForTenant(tenantId), tenant,
            approverUserId, BuiltInRbac.PowerUsersTeamId(tenant), RbacPermissions.ProgramManage,
            $"/v1/controls/{controlId}/draft?program_id={programId}");
        var reviewerMemberId = RbacIds.Member(tenant,
            Uuid.Parse(reviewerUserId, CultureInfo.InvariantCulture)).ToString();
        var approverMemberId = RbacIds.Member(tenant,
            Uuid.Parse(approverUserId, CultureInfo.InvariantCulture)).ToString();
        var initialHistory = await ReadOkAsync(author.ForTenant(tenantId), $"/v1/control-decisions?program_id={programId}&control_id={controlId}");
        Assert.Empty(initialHistory.GetProperty("items").EnumerateArray());
        const string effectiveFrom = "2026-10-01";
        const string approvalRationale = "The independent review confirms this control is ready to operate.";
        var currentPath = $"/v1/controls/{controlId}/current-version?program_id={programId}";
        var exactPath = $"/v1/control-versions/{versionId}?program_id={programId}&control_id={controlId}";
        var effectivePath = $"/v1/controls/{controlId}/effective-version?program_id={programId}&effective_on={effectiveFrom}";

        if (!activationEnabled)
        {
            // Act: this placeholder only reaches the release gate; it is not an accepted review.
            using var refused = await approver.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/draft/approvals/{Guid.NewGuid()}", new
            {
                program_id = programId,
                expected_revision = 1,
                accepted_review_decision_id = Guid.NewGuid(),
                effective_from = effectiveFrom,
                rationale = approvalRationale,
            }, cancellationToken: TestContext.Current.CancellationToken);

            // Assert
            Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
            Assert.Contains(
                "Control review and activation are unavailable until all active event readers are upgraded.",
                await refused.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
            Assert.Equal(initialHistory.GetRawText(),
                (await ReadOkAsync(author.ForTenant(tenantId), $"/v1/control-decisions?program_id={programId}&control_id={controlId}")).GetRawText());
            Assert.Empty((await ReadOkAsync(author.ForTenant(tenantId), $"/v1/control-versions?program_id={programId}&control_id={controlId}"))
                .GetProperty("items").EnumerateArray());
            foreach (var path in new[] { currentPath, exactPath, effectivePath })
            {
                using var absent = await author.ForTenant(tenantId).GetAsync(path, Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.NotFound, absent.StatusCode);
            }
            Assert.Equal(original.GetRawText(),
                (await WaitForRevisionAsync(author.ForTenant(tenantId), $"/v1/controls/{controlId}/draft?program_id={programId}", 1)).GetRawText());
            Assert.Equal(owner.GetRawText(),
                (await ReadOkAsync(author.ForTenant(tenantId), $"/v1/controls/{controlId}/draft-owner-person?program_id={programId}")).GetRawText());
            return;
        }

        // Act
        const string reviewRationale = "The monthly review and retained access listing are complete.";
        var reviewStartedAt = DateTimeOffset.UtcNow;
        using var reviewed = await reviewer.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/draft/reviews/{Guid.NewGuid()}", new
        {
            program_id = programId,
            expected_revision = 1,
            outcome = "accept",
            rationale = reviewRationale,
        }, cancellationToken: TestContext.Current.CancellationToken);
        var reviewCompletedAt = DateTimeOffset.UtcNow;
        Assert.Equal(HttpStatusCode.OK, reviewed.StatusCode);
        var reviewDecision = Assert.Single((await ReadOkAsync(author.ForTenant(tenantId), $"/v1/control-decisions?program_id={programId}&control_id={controlId}"))
            .GetProperty("items").EnumerateArray());
        AssertDecision(reviewDecision, "review", "accept", reviewerMemberId, reviewerEmail, reviewRationale,
            reviewStartedAt, reviewCompletedAt);
        var reviewId = reviewDecision.GetProperty("decision_id").GetGuid();
        var approvalStartedAt = DateTimeOffset.UtcNow;
        using var approved = await approver.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/draft/approvals/{Guid.NewGuid()}", new
        {
            program_id = programId,
            expected_revision = 1,
            accepted_review_decision_id = reviewId,
            effective_from = effectiveFrom,
            rationale = approvalRationale,
        }, cancellationToken: TestContext.Current.CancellationToken);
        var approvalCompletedAt = DateTimeOffset.UtcNow;

        // Assert
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        var publication = await ReadOkAsync(author.ForTenant(tenantId), $"/v1/controls/{controlId}/current-version?program_id={programId}");
        Assert.Equal(tenantId, publication.GetProperty("tenant_id").GetGuid());
        Assert.Equal(programId, publication.GetProperty("program_id").GetGuid());
        Assert.Equal(controlId, publication.GetProperty("control_id").GetGuid());
        Assert.Equal("AC-PUBLICATION-01", publication.GetProperty("identifier").GetString());
        Assert.Equal(versionId, publication.GetProperty("version_id").GetGuid());
        Assert.Equal(1, publication.GetProperty("revision").GetInt32());
        Assert.Equal("approved", publication.GetProperty("status").GetString());
        Assert.Equal("verified_person", publication.GetProperty("owner_resolution").GetString());
        Assert.Equal(personId, publication.GetProperty("owner_person_id").GetGuid());
        Assert.Equal(Guid.Empty, publication.GetProperty("owner_member_id").GetGuid());
        Assert.Equal(designationId, publication.GetProperty("owner_assignment_id").GetGuid());
        Assert.Equal(original.GetProperty("content").GetRawText(),
            publication.GetProperty("content").GetRawText());
        var content = publication.GetProperty("content");
        Assert.Equal("Review access monthly", content.GetProperty("title").GetString());
        Assert.Equal("Ensure access is reviewed", content.GetProperty("objective").GetString());
        Assert.Equal("People with privileged access are reviewed.",
            content.GetProperty("description").GetString());
        Assert.Equal("The security lead reviews the access listing.",
            content.GetProperty("implementation_narrative").GetString());
        Assert.Collection(content.GetProperty("expected_evidence_descriptions").EnumerateArray(),
            item => Assert.Equal("Review record", item.GetString()),
            item => Assert.Equal("Access listing", item.GetString()));
        Assert.Equal(effectiveFrom, publication.GetProperty("effective_from").GetString());
        Assert.Equal(JsonValueKind.Null, publication.GetProperty("effective_until").ValueKind);
        Assert.Equal(JsonValueKind.Null, publication.GetProperty("predecessor_version_id").ValueKind);
        Assert.Equal(reviewId, publication.GetProperty("accepted_review_decision_id").GetGuid());
        var approvalId = publication.GetProperty("approval_decision_id").GetGuid();
        Assert.NotEqual(Guid.Empty, approvalId);
        Assert.NotEqual(reviewId, approvalId);
        Assert.Equal("member", publication.GetProperty("approved_by").GetProperty("kind").GetString());
        Assert.Equal(approverMemberId, publication.GetProperty("approved_by").GetProperty("id").GetString());
        Assert.Equal(approverEmail, publication.GetProperty("approved_by").GetProperty("display").GetString());
        Assert.Equal(approvalRationale, publication.GetProperty("approval_rationale").GetString());
        Assert.InRange(publication.GetProperty("approved_at").GetDateTimeOffset(),
            approvalStartedAt, approvalCompletedAt);
        var history = await ReadOkAsync(author.ForTenant(tenantId), $"/v1/control-decisions?program_id={programId}&control_id={controlId}");
        var decisions = history.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal(2, decisions.Length);
        Assert.Equal(reviewDecision.GetRawText(), decisions[0].GetRawText());
        var approvalDecision = decisions[1];
        AssertDecision(approvalDecision, "approval", "approve", approverMemberId, approverEmail, approvalRationale,
            approvalStartedAt, approvalCompletedAt);
        Assert.Equal(approvalId, approvalDecision.GetProperty("decision_id").GetGuid());
        Assert.Equal(reviewId, approvalDecision.GetProperty("relies_on_decision_id").GetGuid());
        Assert.Equal(publication.GetProperty("approved_by").GetRawText(),
            approvalDecision.GetProperty("actor").GetRawText());
        Assert.Equal(publication.GetProperty("approved_at").GetDateTimeOffset(),
            approvalDecision.GetProperty("decided_at").GetDateTimeOffset());
        await AssertPublicationUnchangedAsync();
        Assert.Equal(publication.GetRawText(),
            (await ReadOkAsync(reviewer.ForTenant(tenantId), $"/v1/controls/{controlId}/effective-version?program_id={programId}&effective_on={effectiveFrom}")).GetRawText());
        using var beforeStart = await author.ForTenant(tenantId).GetAsync(
            $"/v1/controls/{controlId}/effective-version?program_id={programId}&effective_on=2026-09-30", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, beforeStart.StatusCode);

        using var edit = await author.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/draft", new
        {
            command_id = Guid.NewGuid(),
            program_id = programId,
            expected_revision = 1,
            content = Content("Attempt to rewrite the approved control"),
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, edit.StatusCode);
        Assert.Contains("The approved control version is immutable. Propose a successor draft.",
            await edit.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
        await AssertPublicationUnchangedAsync();
        foreach (var path in new[] { currentPath, exactPath, effectivePath })
        {
            using var denied = await outsider.ForTenant(tenantId).GetAsync(path, Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        }
        await AssertPublicationUnchangedAsync();

        async Task<(string UserId, string Email)> InvitePersonalMemberAsync(HttpClient client, string role)
        {
            var email = $"control-publication-{role}-{Guid.NewGuid():N}@example.com";
            var invitationId = Uuid.CreateVersion4();
            using var invited = await author.ForTenant(tenantId).PutAsJsonAsync($"/v1/member-invitations/{invitationId}", new
            {
                email_address = email,
                built_in_role = BuiltInRbac.ComplianceManagementRole,
            });
            Assert.Equal(HttpStatusCode.OK, invited.StatusCode);
            var token = await TenantInvitationE2ETests.WaitForInvitationDeliveryReadyAsync(factory,
                tenant, email);
            var userId = await TenantInvitationTestSupport.LoginAsync(client, email);
            await TenantInvitationTestSupport.VerifyEmailAsync(factory, client, userId, email);
            using var accepted = await client.ForTenant(tenantId).PutAsJsonAsync($"/v1/invitations/{invitationId}/acceptance",
                new { email_address = email, token });
            Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
            return (userId, email);
        }

        static async Task<JsonElement> ReadOkAsync(TenantHttpClient client, string path)
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await ReadAsync(response);
        }

        void AssertDecision(JsonElement decision, string kind, string outcome, string memberId,
            string display, string rationale, DateTimeOffset startedAt, DateTimeOffset completedAt)
        {
            Assert.Equal(tenantId, decision.GetProperty("tenant_id").GetGuid());
            Assert.Equal(programId, decision.GetProperty("program_id").GetGuid());
            Assert.Equal(controlId, decision.GetProperty("control_id").GetGuid());
            Assert.NotEqual(Guid.Empty, decision.GetProperty("decision_id").GetGuid());
            Assert.Equal(versionId, decision.GetProperty("version_id").GetGuid());
            Assert.Equal(1, decision.GetProperty("revision").GetInt32());
            Assert.Equal(kind, decision.GetProperty("kind").GetString());
            Assert.Equal(outcome, decision.GetProperty("outcome").GetString());
            Assert.Equal(rationale, decision.GetProperty("rationale").GetString());
            Assert.Equal("member", decision.GetProperty("actor").GetProperty("kind").GetString());
            Assert.Equal(memberId, decision.GetProperty("actor").GetProperty("id").GetString());
            Assert.Equal(display, decision.GetProperty("actor").GetProperty("display").GetString());
            Assert.InRange(decision.GetProperty("decided_at").GetDateTimeOffset(), startedAt, completedAt);
        }

        async Task AssertPublicationUnchangedAsync()
        {
            foreach (var path in new[] { currentPath, exactPath, effectivePath })
                Assert.Equal(publication.GetRawText(), (await ReadOkAsync(author.ForTenant(tenantId), path)).GetRawText());
            Assert.Equal(history.GetRawText(), (await ReadOkAsync(author.ForTenant(tenantId), $"/v1/control-decisions?program_id={programId}&control_id={controlId}")).GetRawText());
        }
    }

    [Fact]
    public async Task ShouldRetainIndependentReviewHistoryGivenConfiguredPersonalHttpDraftJourney()
    {
        // Arrange
        await using var factory = E2EAppFactory.Create(broker).WithWebHostBuilder(host =>
        {
            host.ConfigureServices(services => services.AddPortia().AddWorkers());
            host.UseSetting("Compliance:Controls:ActivationEnabled", "true");
        });
        using var author = factory.CreateClient();
        using var reviewer = factory.CreateClient();
        var authorEmail = $"control-review-author-{Guid.NewGuid():N}@example.com";
        var authorUserId = await TenantInvitationTestSupport.LoginAsync(author, authorEmail);
        await TenantInvitationTestSupport.VerifyEmailAsync(factory, author, authorUserId, authorEmail);
        var (tenantId, programId) = await CreateProgramAsync(author);
        var reviewerEmail = $"control-reviewer-{Guid.NewGuid():N}@example.com";
        var reviewerInvitationId = Uuid.CreateVersion4();
        using var invited = await author.ForTenant(tenantId).PutAsJsonAsync($"/v1/member-invitations/{reviewerInvitationId}", new
        {
            email_address = reviewerEmail,
            built_in_role = BuiltInRbac.ComplianceManagementRole,
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, invited.StatusCode);
        var tenant = Uuid.Parse(tenantId.ToString(), CultureInfo.InvariantCulture);
        var token = await TenantInvitationE2ETests.WaitForInvitationDeliveryReadyAsync(factory,
            tenant, reviewerEmail);
        var reviewerUserId = await TenantInvitationTestSupport.LoginAsync(reviewer, reviewerEmail);
        await TenantInvitationTestSupport.VerifyEmailAsync(factory, reviewer, reviewerUserId,
            reviewerEmail);
        Assert.NotEqual(authorUserId, reviewerUserId);
        using var acceptedInvitation = await reviewer.ForTenant(tenantId).PutAsJsonAsync($"/v1/invitations/{reviewerInvitationId}/acceptance", new
        {
            email_address = reviewerEmail,
            token,
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, acceptedInvitation.StatusCode);
        await TeamAuthorityE2ESupport.WaitForPowerUsersTeamRoleAsync(author, tenant);
        using var created = await author.ForTenant(tenantId).PutAsJsonAsync("/v1/controls/AC-REVIEW-01", new
        {
            program_id = programId,
            content = Content("Review access quarterly"),
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var controlId = (await ReadAsync(created)).GetProperty("control_id").GetString();
        var original = await WaitForRevisionAsync(author.ForTenant(tenantId), $"/v1/controls/{controlId}/draft?program_id={programId}", 1);
        var versionId = original.GetProperty("draft_version_id").GetGuid();
        Assert.NotEqual(Guid.Empty, versionId);
        Assert.Equal(1, original.GetProperty("revision").GetInt32());
        Assert.Equal("Review access quarterly",
            original.GetProperty("content").GetProperty("title").GetString());
        await TenantInvitationE2ETests.WaitForMemberAccessReadyAsync(factory, reviewer.ForTenant(tenantId), tenant,
            reviewerUserId, BuiltInRbac.PowerUsersTeamId(tenant), RbacPermissions.ProgramManage,
            $"/v1/controls/{controlId}/draft?program_id={programId}");
        var reviewerMemberId = RbacIds.Member(tenant,
            Uuid.Parse(reviewerUserId, CultureInfo.InvariantCulture)).ToString();
        const string requestedChange = "Review privileged access monthly and retain the access listing.";
        const string acceptanceReason = "The monthly review and expected access listing are clear.";

        // Act
        var requestChangesStartedAt = DateTimeOffset.UtcNow;
        using var requestChanges = await reviewer.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/draft/reviews/{Guid.NewGuid()}", new
        {
            program_id = programId,
            expected_revision = 1,
            outcome = "request_changes",
            rationale = requestedChange,
        }, cancellationToken: TestContext.Current.CancellationToken);
        var requestChangesCompletedAt = DateTimeOffset.UtcNow;
        Assert.Equal(HttpStatusCode.OK, requestChanges.StatusCode);
        using var requestedHistory = await author.ForTenant(tenantId).GetAsync($"/v1/control-decisions?program_id={programId}&control_id={controlId}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, requestedHistory.StatusCode);
        var firstDecision = Assert.Single((await ReadAsync(requestedHistory))
            .GetProperty("items").EnumerateArray());
        AssertReviewDecision(firstDecision, 1, "request_changes", requestedChange,
            requestChangesStartedAt, requestChangesCompletedAt);

        using var revisedResponse = await author.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/draft", new
        {
            command_id = Guid.NewGuid(),
            program_id = programId,
            expected_revision = 1,
            content = Content("Review access monthly"),
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, revisedResponse.StatusCode);
        var revised = await WaitForRevisionAsync(author.ForTenant(tenantId), $"/v1/controls/{controlId}/draft?program_id={programId}", 2);
        Assert.Equal(versionId, revised.GetProperty("draft_version_id").GetGuid());
        Assert.Equal(2, revised.GetProperty("revision").GetInt32());
        Assert.Equal("Review access monthly",
            revised.GetProperty("content").GetProperty("title").GetString());
        using var revisedHistory = await author.ForTenant(tenantId).GetAsync($"/v1/control-decisions?program_id={programId}&control_id={controlId}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, revisedHistory.StatusCode);
        Assert.Equal(firstDecision.GetRawText(), Assert.Single((await ReadAsync(revisedHistory))
            .GetProperty("items").EnumerateArray()).GetRawText());

        using var staleReview = await reviewer.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/draft/reviews/{Guid.NewGuid()}", new
        {
            program_id = programId,
            expected_revision = 1,
            outcome = "accept",
            rationale = acceptanceReason,
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, staleReview.StatusCode);
        using var refusedHistory = await author.ForTenant(tenantId).GetAsync($"/v1/control-decisions?program_id={programId}&control_id={controlId}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, refusedHistory.StatusCode);
        Assert.Equal(firstDecision.GetRawText(), Assert.Single((await ReadAsync(refusedHistory))
            .GetProperty("items").EnumerateArray()).GetRawText());

        var acceptStartedAt = DateTimeOffset.UtcNow;
        using var acceptedReview = await reviewer.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/draft/reviews/{Guid.NewGuid()}", new
        {
            program_id = programId,
            expected_revision = 2,
            outcome = "accept",
            rationale = acceptanceReason,
        }, cancellationToken: TestContext.Current.CancellationToken);
        var acceptCompletedAt = DateTimeOffset.UtcNow;
        using var finalHistory = await author.ForTenant(tenantId).GetAsync($"/v1/control-decisions?program_id={programId}&control_id={controlId}", Xunit.TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, acceptedReview.StatusCode);
        Assert.Equal(HttpStatusCode.OK, finalHistory.StatusCode);
        var decisions = (await ReadAsync(finalHistory)).GetProperty("items").EnumerateArray()
            .ToArray();
        Assert.Equal(2, decisions.Length);
        Assert.Equal(firstDecision.GetRawText(), decisions[0].GetRawText());
        AssertReviewDecision(decisions[1], 2, "accept", acceptanceReason, acceptStartedAt,
            acceptCompletedAt);
        Assert.NotEqual(decisions[0].GetProperty("decision_id").GetGuid(),
            decisions[1].GetProperty("decision_id").GetGuid());

        void AssertReviewDecision(JsonElement decision, int revision, string outcome,
            string rationale, DateTimeOffset startedAt, DateTimeOffset completedAt)
        {
            Assert.Equal(tenantId, decision.GetProperty("tenant_id").GetGuid());
            Assert.Equal(programId, decision.GetProperty("program_id").GetGuid());
            Assert.Equal(controlId, decision.GetProperty("control_id").GetString());
            Assert.NotEqual(Guid.Empty, decision.GetProperty("decision_id").GetGuid());
            Assert.Equal(versionId, decision.GetProperty("version_id").GetGuid());
            Assert.Equal(revision, decision.GetProperty("revision").GetInt32());
            Assert.Equal("review", decision.GetProperty("kind").GetString());
            Assert.Equal(outcome, decision.GetProperty("outcome").GetString());
            Assert.Equal(rationale, decision.GetProperty("rationale").GetString());
            var actor = decision.GetProperty("actor");
            Assert.Equal("member", actor.GetProperty("kind").GetString());
            Assert.Equal(reviewerMemberId, actor.GetProperty("id").GetString());
            Assert.False(string.IsNullOrWhiteSpace(actor.GetProperty("display").GetString()));
            Assert.InRange(decision.GetProperty("decided_at").GetDateTimeOffset(), startedAt,
                completedAt);
        }
    }

    [Fact]
    public async Task ShouldPreserveDraftHistoryAndDenyDisclosureGivenStandaloneHost()
    {
        // Arrange
        await using var factory = E2EAppFactory.Create(broker);
        using var owner = factory.CreateClient();
        using var outsider = factory.CreateClient();
        await TenantInvitationTestSupport.LoginAsync(owner,
            $"control-owner-{Guid.NewGuid():N}@example.com");
        await TenantInvitationTestSupport.LoginAsync(outsider,
            $"control-outsider-{Guid.NewGuid():N}@example.com");
        var (tenantId, programId) = await CreateProgramAsync(owner);
        var content = Content("Review access quarterly");
        using var emptyResponse = await owner.ForTenant(tenantId).GetAsync($"/v1/controls?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
        var empty = await ReadAsync(emptyResponse);

        // Act
        using var createdResponse = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{" ac-01 "}", new
        {
            program_id = programId,
            content,
        }, cancellationToken: TestContext.Current.CancellationToken);
        var registration = await ReadAsync(createdResponse);
        var controlId = registration.GetProperty("control_id").GetString();
        using var duplicate = await owner.ForTenant(tenantId).PutAsJsonAsync("/v1/controls/AC-01", new
        {
            program_id = programId,
            content,
        }, cancellationToken: TestContext.Current.CancellationToken);
        using var changedDuplicate = await owner.ForTenant(tenantId).PutAsJsonAsync("/v1/controls/AC-01", new
        {
            program_id = programId,
            content = Content("Different control"),
        }, cancellationToken: TestContext.Current.CancellationToken);
        var original = await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/controls/{controlId}/draft?program_id={programId}", 1);
        using var revisedResponse = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/draft", new
        {
            command_id = Guid.NewGuid(),
            program_id = programId,
            expected_revision = 1,
            content = Content("Review access monthly"),
        }, cancellationToken: TestContext.Current.CancellationToken);
        using var stale = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/draft", new
        {
            command_id = Guid.NewGuid(),
            program_id = programId,
            expected_revision = 1,
            content = Content("Stale edit"),
        }, cancellationToken: TestContext.Current.CancellationToken);
        var revised = await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/controls/{controlId}/draft?program_id={programId}", 2);
        using var revisionOne = await owner.ForTenant(tenantId).GetAsync($"/v1/control-draft-revision?program_id={programId}&control_id={controlId}&revision=1", Xunit.TestContext.Current.CancellationToken);
        using var revisionTwo = await owner.ForTenant(tenantId).GetAsync($"/v1/control-draft-revision?program_id={programId}&control_id={controlId}&revision=2", Xunit.TestContext.Current.CancellationToken);
        var firstHistory = await WaitForHistoryPageAsync(owner.ForTenant(tenantId),
            $"/v1/controls/{controlId}/draft-revisions?program_id={programId}&limit=1&minimum_control_draft_revision=2");
        var historyCursor = firstHistory.NextCursor();
        Assert.NotNull(historyCursor);
        var secondHistory = await WaitForHistoryPageAsync(owner.ForTenant(tenantId),
            $"/v1/controls/{controlId}/draft-revisions?program_id={programId}&limit=1&cursor={Uri.EscapeDataString(historyCursor!)}");
        using var futureHistory = await owner.ForTenant(tenantId).GetAsync(
            $"/v1/controls/{controlId}/draft-revisions?program_id={programId}&minimum_control_draft_revision=3", Xunit.TestContext.Current.CancellationToken);
        using var invalidMinimumHistory = await owner.ForTenant(tenantId).GetAsync(
            $"/v1/controls/{controlId}/draft-revisions?program_id={programId}&minimum_control_draft_revision=0", Xunit.TestContext.Current.CancellationToken);
        using var malformedHistoryCursor = await owner.ForTenant(tenantId).GetAsync($"/v1/controls/{controlId}/draft-revisions?program_id={programId}&cursor=not-a-cursor", Xunit.TestContext.Current.CancellationToken);
        using var listedResponse = await owner.ForTenant(tenantId).GetAsync($"/v1/controls?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
        var listed = await ReadAsync(listedResponse);
        using var outsiderRead = await outsider.ForTenant(tenantId).GetAsync($"/v1/controls/{controlId}/draft?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
        using var outsiderList = await outsider.ForTenant(tenantId).GetAsync($"/v1/controls?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
        using var outsiderHistory = await outsider.ForTenant(tenantId).GetAsync($"/v1/controls/{controlId}/draft-revisions?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
        using var outsiderRevise = await outsider.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/draft", new
        {
            command_id = Guid.NewGuid(),
            program_id = programId,
            expected_revision = 2,
            content = Content("Unauthorized edit"),
        }, cancellationToken: TestContext.Current.CancellationToken);
        using var otherProgram = await owner.ForTenant(tenantId).GetAsync($"/v1/controls/{controlId}/draft?program_id={Guid.NewGuid()}", Xunit.TestContext.Current.CancellationToken);
        var otherTenant = await CreateProgramAsync(owner);
        using var otherTenantRead = await owner.ForTenant(otherTenant.TenantId).GetAsync($"/v1/controls/{controlId}/draft?program_id={otherTenant.ProgramId}", Xunit.TestContext.Current.CancellationToken);
        using var otherTenantHistory = await owner.ForTenant(otherTenant.TenantId).GetAsync($"/v1/controls/{controlId}/draft-revisions?program_id={otherTenant.ProgramId}", Xunit.TestContext.Current.CancellationToken);
        using var otherTenantRevise = await owner.ForTenant(otherTenant.TenantId).PutAsJsonAsync($"/v1/controls/{controlId}/draft", new
        {
            command_id = Guid.NewGuid(),
            program_id = otherTenant.ProgramId,
            expected_revision = 2,
            content = Content("Cross-organization edit"),
        }, cancellationToken: TestContext.Current.CancellationToken);
        var afterOtherTenantRevise = await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/controls/{controlId}/draft?program_id={programId}", 2);
        using var oversized = await owner.ForTenant(tenantId).PutAsJsonAsync("/v1/controls/OVERSIZED-01", new
        {
            program_id = programId,
            content = new
            {
                title = "Oversized draft",
                objective = "Review access",
                description = "A bounded draft",
                implementation_narrative = new string('n', 12000),
                expected_evidence_descriptions = Enumerable.Repeat(new string('e', 2000), 20)
                    .ToArray(),
            },
        }, cancellationToken: TestContext.Current.CancellationToken);
        var controlEvents = new List<DomainEvent>();
        var store = factory.Services.GetRequiredService<IEventStore>();
        await foreach (var record in store.ReadAsync(
                           EventStreamPattern.ForPattern(tenantId.ToString(), "controls"),
                           EventCursor.Start, CancellationToken.None))
            controlEvents.Add(record.Event);

        // Assert
        Assert.Equal(HttpStatusCode.OK, emptyResponse.StatusCode);
        Assert.Empty(empty.GetProperty("items").EnumerateArray());
        Assert.Equal(HttpStatusCode.OK, createdResponse.StatusCode);
        Assert.Equal("AC-01", registration.GetProperty("identifier").GetString());
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, changedDuplicate.StatusCode);
        Assert.Equal("draft", original.GetProperty("status").GetString());
        Assert.Equal("unresolved", original.GetProperty("owner_resolution").GetString());
        Assert.Equal("unresolved", original.GetProperty("applicability_resolution").GetString());
        Assert.Equal(HttpStatusCode.OK, revisedResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("Review access monthly", revised.GetProperty("content")
            .GetProperty("title").GetString());
        Assert.Equal(HttpStatusCode.OK, revisionOne.StatusCode);
        Assert.Equal(HttpStatusCode.OK, revisionTwo.StatusCode);
        Assert.Equal("Review access quarterly", (await ReadAsync(revisionOne))
            .GetProperty("content").GetProperty("title").GetString());
        Assert.Equal("Review access monthly", (await ReadAsync(revisionTwo))
            .GetProperty("content").GetProperty("title").GetString());
        Assert.Equal([1L], firstHistory.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("revision").GetInt64()));
        Assert.Equal("Review access quarterly", firstHistory.GetProperty("items")[0]
            .GetProperty("content").GetProperty("title").GetString());
        Assert.Equal([2L], secondHistory.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("revision").GetInt64()));
        Assert.Equal("Review access monthly", secondHistory.GetProperty("items")[0]
            .GetProperty("content").GetProperty("title").GetString());
        Assert.Equal(HttpStatusCode.Conflict, futureHistory.StatusCode);
        Assert.Equal("true", futureHistory.Headers.GetValues("Portia-Transient").Single());
        Assert.Equal(HttpStatusCode.BadRequest, invalidMinimumHistory.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, malformedHistoryCursor.StatusCode);
        Assert.Single(listed.GetProperty("items").EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, outsiderRead.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, outsiderList.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, outsiderHistory.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, outsiderRevise.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherProgram.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherTenantRead.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherTenantHistory.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherTenantRevise.StatusCode);
        Assert.Equal(2, afterOtherTenantRevise.GetProperty("revision").GetInt32());
        var unchangedContent = afterOtherTenantRevise.GetProperty("content");
        Assert.Equal("Review access monthly", unchangedContent.GetProperty("title").GetString());
        Assert.Equal("Ensure access is reviewed", unchangedContent.GetProperty("objective").GetString());
        Assert.Equal("People with privileged access are reviewed.",
            unchangedContent.GetProperty("description").GetString());
        Assert.Equal("The security lead reviews the access listing.",
            unchangedContent.GetProperty("implementation_narrative").GetString());
        Assert.Equal(["Review record", "Access listing"],
            unchangedContent.GetProperty("expected_evidence_descriptions").EnumerateArray()
                .Select(item => item.GetString()));
        Assert.Equal(HttpStatusCode.BadRequest, oversized.StatusCode);
        Assert.Equal(2, controlEvents.Count);
        await using (var mcp = await McpScenario.ConnectAsync(owner,
                         new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
        {
            var mcpControlId = ControlDraft.IdFor(Uuid.FromGuid(tenantId),
                Uuid.FromGuid(programId), "MCP-01");
            _ = await mcp.When("bdgrz.control.draft.create", new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId,
                ["program_id"] = programId,
                ["identifier"] = "MCP-01",
                ["content"] = Content("Review access through MCP"),
            }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            _ = await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/controls/{mcpControlId}/draft?program_id={programId}", 1);
            _ = await mcp.When("bdgrz.control.draft.revise", new Dictionary<string, object?>
            {
                ["command_id"] = Guid.NewGuid(),
                ["tenant_id"] = tenantId,
                ["program_id"] = programId,
                ["control_id"] = mcpControlId,
                ["expected_revision"] = 1,
                ["content"] = Content("Review access through MCP monthly"),
            }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            var mcpRevised = await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/controls/{mcpControlId}/draft?program_id={programId}", 2);
            Assert.Equal("Review access through MCP monthly", mcpRevised.GetProperty("content")
                .GetProperty("title").GetString());
            _ = await mcp.When("bdgrz.control.draft.get", new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId,
                ["program_id"] = programId,
                ["control_id"] = controlId,
            }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            _ = await mcp.When("bdgrz.control.draft.list", new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId,
                ["program_id"] = programId,
            }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            _ = await mcp.When("bdgrz.control.draft.revision.get",
                new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantId,
                    ["program_id"] = programId,
                    ["control_id"] = controlId,
                    ["revision"] = 1,
                }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            _ = await mcp.When("bdgrz.control.draft.revisions.list",
                new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantId,
                    ["program_id"] = programId,
                    ["control_id"] = controlId,
                    ["limit"] = 1,
                    ["minimum_control_draft_revision"] = 2,
                }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            var futureHistoryMcp = await mcp.When("bdgrz.control.draft.revisions.list",
                new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantId,
                    ["program_id"] = programId,
                    ["control_id"] = controlId,
                    ["minimum_control_draft_revision"] = 3,
                }, Xunit.TestContext.Current.CancellationToken).ExpectFailure("Conflict");
            Assert.True(Assert.IsType<JsonElement>(futureHistoryMcp.Error)
                .GetProperty("isTransient").GetBoolean());
            var invalidMinimumHistoryMcp = await mcp.When("bdgrz.control.draft.revisions.list",
                new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantId,
                    ["program_id"] = programId,
                    ["control_id"] = controlId,
                    ["minimum_control_draft_revision"] = 0,
                }, Xunit.TestContext.Current.CancellationToken).ExpectFailure("Validation");
            Assert.False(Assert.IsType<JsonElement>(invalidMinimumHistoryMcp.Error)
                .GetProperty("isTransient").GetBoolean());
        }
        await using (var mcp = await McpScenario.ConnectAsync(outsider,
                         new Uri(outsider.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
        {
            _ = await mcp.When("bdgrz.control.draft.create", new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId,
                ["program_id"] = programId,
                ["identifier"] = "MCP-NO-ACCESS",
                ["content"] = Content("Unauthorized MCP control"),
            }, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
            _ = await mcp.When("bdgrz.control.draft.revise", new Dictionary<string, object?>
            {
                ["command_id"] = Guid.NewGuid(),
                ["tenant_id"] = tenantId,
                ["program_id"] = programId,
                ["control_id"] = controlId,
                ["expected_revision"] = 2,
                ["content"] = Content("Unauthorized MCP revision"),
            }, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
            _ = await mcp.When("bdgrz.control.draft.get", new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId,
                ["program_id"] = programId,
                ["control_id"] = controlId,
            }, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
            _ = await mcp.When("bdgrz.control.draft.list", new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId,
                ["program_id"] = programId,
            }, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
            _ = await mcp.When("bdgrz.control.draft.revision.get",
                new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantId,
                    ["program_id"] = programId,
                    ["control_id"] = controlId,
                    ["revision"] = 1,
                }, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
            _ = await mcp.When("bdgrz.control.draft.revisions.list",
                new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenantId,
                    ["program_id"] = programId,
                    ["control_id"] = controlId,
                }, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
        }
        using var openApiResponse = await owner.GetAsync("/openapi/v1.json", TestContext.Current.CancellationToken);
        var openApi = await ReadAsync(openApiResponse);
        Assert.Equal(HttpStatusCode.OK, openApiResponse.StatusCode);
        var paths = openApi.GetProperty("paths");
        var createOperation = paths.GetProperty("/v1/controls/{identifier}").GetProperty("put");
        var createSchema = createOperation.GetProperty("requestBody")
            .GetProperty("content").GetProperty("application/json").GetProperty("schema");
        Assert.Contains(createOperation.GetProperty("parameters").EnumerateArray(), parameter =>
            parameter.GetProperty("name").GetString() == "identifier" &&
            parameter.GetProperty("in").GetString() == "path");
        Assert.True(createSchema.GetProperty("properties").TryGetProperty("content", out _));
        Assert.False(createSchema.GetProperty("properties").TryGetProperty("tenant_id", out _));
        Assert.True(paths.GetProperty(
                "/v1/controls/{control_id}/draft")
            .TryGetProperty("put", out _));
        var historyOperation = paths.GetProperty(
                "/v1/controls/{control_id}/draft-revisions")
            .GetProperty("get");
        Assert.True(historyOperation.GetProperty("responses").TryGetProperty("200", out _));
        Assert.True(historyOperation.GetProperty("responses").TryGetProperty("400", out _));
        foreach (var name in new[] { "limit", "cursor", "minimum_control_draft_revision" })
            Assert.Contains(historyOperation.GetProperty("parameters").EnumerateArray(), parameter =>
                parameter.GetProperty("name").GetString() == name &&
                parameter.GetProperty("in").GetString() == "query");
        using var secondControl = await owner.ForTenant(tenantId).PutAsJsonAsync("/v1/controls/AC-02", new
        {
            program_id = programId,
            content = Content("Review vendor access"),
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, secondControl.StatusCode);
        var secondControlId = (await ReadAsync(secondControl)).GetProperty("control_id").GetString();
        _ = await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/controls/{secondControlId}/draft?program_id={programId}", 1);
        _ = await WaitForHistoryPageAsync(owner.ForTenant(tenantId),
            $"/v1/controls/{secondControlId}/draft-revisions?program_id={programId}&minimum_control_draft_revision=1");
        using var crossControlHistoryCursor = await owner.ForTenant(tenantId).GetAsync(
            $"/v1/controls/{secondControlId}/draft-revisions?program_id={programId}&cursor={Uri.EscapeDataString(historyCursor!)}", Xunit.TestContext.Current.CancellationToken);
        using var firstPageResponse = await owner.ForTenant(tenantId).GetAsync($"/v1/controls?program_id={programId}&limit=1", Xunit.TestContext.Current.CancellationToken);
        var firstPage = await ReadAsync(firstPageResponse);
        var cursor = firstPage.NextCursor();
        Assert.NotNull(cursor);
        using var malformedCursor = await owner.ForTenant(tenantId).GetAsync($"/v1/controls?program_id={programId}&cursor=not-a-cursor", Xunit.TestContext.Current.CancellationToken);
        using var invalidLimit = await owner.ForTenant(tenantId).GetAsync($"/v1/controls?program_id={programId}&limit=201", Xunit.TestContext.Current.CancellationToken);
        var secondProgramId = await CreateProgramForTenantAsync(owner, tenantId);
        using var crossProgramCursor = await owner.ForTenant(tenantId).GetAsync($"/v1/controls?program_id={secondProgramId}&cursor={Uri.EscapeDataString(cursor)}", Xunit.TestContext.Current.CancellationToken);
        using var crossProgramHistory = await owner.ForTenant(tenantId).GetAsync($"/v1/controls/{controlId}/draft-revisions?program_id={secondProgramId}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, malformedCursor.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidLimit.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, crossProgramCursor.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, crossControlHistoryCursor.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, crossProgramHistory.StatusCode);
    }

    [Fact]
    public async Task ShouldPersistApplicabilityAndFailClosedOnDiscardGivenStandaloneHost()
    {
        // Arrange
        await using var factory = E2EAppFactory.Create(broker);
        using var owner = factory.CreateClient();
        await TenantInvitationTestSupport.LoginAsync(owner,
            $"control-declarations-{Guid.NewGuid():N}@example.com");
        var (tenantId, programId) = await CreateProgramAsync(owner);
        var content = DeclaredContent("Review privileged access");

        // Act
        using var created = await owner.ForTenant(tenantId).PutAsJsonAsync("/v1/controls/AC-DECLARED", new
        {
            program_id = programId,
            content,
        }, cancellationToken: TestContext.Current.CancellationToken);
        var registration = await ReadAsync(created);
        var controlId = registration.GetProperty("control_id").GetString();
        var draft = await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/controls/{controlId}/draft?program_id={programId}", 1);
        using var discarded = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/draft/discards/{Guid.NewGuid()}", new
        {
            program_id = programId,
            expected_revision = 1,
            rationale = "This is still linked to a proposed applicability entry.",
        }, cancellationToken: TestContext.Current.CancellationToken);
        using var wrongProgram = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/draft", new
        {
            command_id = Guid.NewGuid(),
            program_id = Guid.NewGuid(),
            expected_revision = 1,
            content = GovernedApplicationContent("Wrong-program revision", Guid.NewGuid()),
        }, cancellationToken: TestContext.Current.CancellationToken);
        using var staleInvalid = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/draft", new
        {
            command_id = Guid.NewGuid(),
            program_id = programId,
            expected_revision = 0,
            content = GovernedApplicationContent("Stale invalid revision", Guid.NewGuid()),
        }, cancellationToken: TestContext.Current.CancellationToken);
        var staleInvalidBody = await staleInvalid.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var nullContent = await owner.ForTenant(tenantId).PutAsJsonAsync("/v1/controls/AC-NULL-CONTENT", new
        {
            program_id = programId,
            content = (object?)null,
        }, cancellationToken: TestContext.Current.CancellationToken);
        using var nullEvidence = await owner.ForTenant(tenantId).PutAsJsonAsync("/v1/controls/AC-NULL-EVIDENCE", new
        {
            program_id = programId,
            content = new
            {
                title = "Null expected evidence",
                objective = "Ensure access is reviewed",
                description = "People with privileged access are reviewed.",
                implementation_narrative = "The security lead reviews the access listing.",
                expected_evidence_descriptions = (object?)null,
            },
        }, cancellationToken: TestContext.Current.CancellationToken);
        using var nullApplicabilityEntry = await owner.ForTenant(tenantId).PutAsJsonAsync("/v1/controls/AC-NULL-ENTRY", new
        {
            program_id = programId,
            content = new
            {
                title = "Null applicability entry",
                objective = "Ensure access is reviewed",
                description = "People with privileged access are reviewed.",
                implementation_narrative = "The security lead reviews the access listing.",
                expected_evidence_descriptions = new List<string> { "Review record" },
                applicability = new List<object?> { null },
            },
        }, cancellationToken: TestContext.Current.CancellationToken);
        using var invalid = await owner.ForTenant(tenantId).PutAsJsonAsync("/v1/controls/AC-EMPTY-REF", new
        {
            program_id = programId,
            content = GovernedApplicationContent("Invalid application reference", Guid.Empty),
        }, cancellationToken: TestContext.Current.CancellationToken);
        using var malformedGoverned = await owner.ForTenant(tenantId).PutAsJsonAsync("/v1/controls/AC-MALFORMED-GOVERNED", new
        {
            program_id = programId,
            content = new
            {
                title = "Malformed governed reference",
                objective = "Ensure access is reviewed",
                description = "People with privileged access are reviewed.",
                implementation_narrative = "The security lead reviews the access listing.",
                expected_evidence_descriptions = new List<string> { "Review record" },
                applicability = new[]
                {
                    new
                    {
                        entry_id = Guid.NewGuid(),
                        subject_type = "application",
                        subject = " ",
                        governed_record_id = Guid.NewGuid(),
                        rationale = "This malformed reference must not query inventory.",
                        unresolved = false,
                    },
                },
            },
        }, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.Equal("declared_unverified", draft.GetProperty("owner_resolution").GetString());
        Assert.Equal("unresolved", draft.GetProperty("applicability_resolution").GetString());
        Assert.Equal("Security lead", draft.GetProperty("content")
            .GetProperty("owner_reference").GetString());
        var applicability = draft.GetProperty("content").GetProperty("applicability");
        Assert.Equal("risk", applicability[0].GetProperty("subject_type").GetString());
        Assert.True(applicability[0].GetProperty("unresolved").GetBoolean());
        Assert.Equal(HttpStatusCode.Conflict, discarded.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, wrongProgram.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, staleInvalid.StatusCode);
        Assert.Contains("revision: 1", staleInvalidBody, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, nullContent.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, nullEvidence.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, nullApplicabilityEntry.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, malformedGoverned.StatusCode);
    }

    [Fact]
    public async Task ShouldDiscardUnlinkedDraftThroughHttpAndMcpGivenStandaloneHost()
    {
        // Arrange
        await using var factory = E2EAppFactory.Create(broker);
        using var owner = factory.CreateClient();
        using var outsider = factory.CreateClient();
        await TenantInvitationTestSupport.LoginAsync(owner,
            $"control-discard-owner-{Guid.NewGuid():N}@example.com");
        await TenantInvitationTestSupport.LoginAsync(outsider,
            $"control-discard-outsider-{Guid.NewGuid():N}@example.com");
        var (tenantId, programId) = await CreateProgramAsync(owner);

        // Act
        using var created = await owner.ForTenant(tenantId).PutAsJsonAsync("/v1/controls/AC-DISCARD", new
        {
            program_id = programId,
            content = Content("Discardable draft"),
        }, cancellationToken: TestContext.Current.CancellationToken);
        var registration = await ReadAsync(created);
        var controlId = registration.GetProperty("control_id").GetString();
        _ = await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/controls/{controlId}/draft?program_id={programId}", 1);
        using var outsiderDiscard = await outsider.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/draft/discards/{Guid.NewGuid()}", new
        {
            program_id = programId,
            expected_revision = 1,
            rationale = "Outsiders cannot discard this.",
        }, cancellationToken: TestContext.Current.CancellationToken);
        await using var outsiderMcp = await McpScenario.ConnectAsync(outsider,
            new Uri(outsider.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);
        _ = await outsiderMcp.When("bdgrz.control.draft.discard", new Dictionary<string, object?>
        {
            ["command_id"] = Guid.NewGuid(),
            ["tenant_id"] = tenantId,
            ["program_id"] = programId,
            ["control_id"] = controlId,
            ["expected_revision"] = 1,
            ["rationale"] = "Outsiders cannot discard this through MCP.",
        }, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
        using var blankRationale = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/draft/discards/{Guid.NewGuid()}", new
        {
            program_id = programId,
            expected_revision = 1,
            rationale = " ",
        }, cancellationToken: TestContext.Current.CancellationToken);
        using var wrongProgramDiscard = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/draft/discards/{Guid.NewGuid()}", new
        {
            program_id = Guid.NewGuid(),
            expected_revision = 1,
            rationale = "A different program cannot discard this draft.",
        }, cancellationToken: TestContext.Current.CancellationToken);
        using var discarded = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/draft/discards/{Guid.NewGuid()}", new
        {
            program_id = programId,
            expected_revision = 1,
            rationale = "This draft is not needed.",
        }, cancellationToken: TestContext.Current.CancellationToken);
        using var discardedCurrent = await owner.ForTenant(tenantId).GetAsync($"/v1/controls/{controlId}/draft?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
        using var discardedHistory = await owner.ForTenant(tenantId).GetAsync($"/v1/controls/{controlId}/draft-revisions?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
        using var discardedRevision = await owner.ForTenant(tenantId).GetAsync($"/v1/control-draft-revision?program_id={programId}&control_id={controlId}&revision=1", Xunit.TestContext.Current.CancellationToken);
        var mcpControlId = ControlDraft.IdFor(Uuid.FromGuid(tenantId), Uuid.FromGuid(programId),
            "MCP-DISCARD");
        await using var mcp = await McpScenario.ConnectAsync(owner,
            new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);
        _ = await mcp.When("bdgrz.control.draft.create", new Dictionary<string, object?>
        {
            ["tenant_id"] = tenantId,
            ["program_id"] = programId,
            ["identifier"] = "MCP-DISCARD",
            ["content"] = Content("Discard through MCP"),
        }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
        _ = await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/controls/{mcpControlId}/draft?program_id={programId}", 1);
        _ = await mcp.When("bdgrz.control.draft.discard", new Dictionary<string, object?>
        {
            ["command_id"] = Guid.NewGuid(),
            ["tenant_id"] = tenantId,
            ["program_id"] = programId,
            ["control_id"] = mcpControlId,
            ["expected_revision"] = 1,
            ["rationale"] = "MCP draft is not needed.",
        }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
        using var mcpDiscarded = await owner.ForTenant(tenantId).GetAsync($"/v1/controls/{mcpControlId}/draft?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
        using var openApiResponse = await owner.GetAsync("/openapi/v1.json", TestContext.Current.CancellationToken);
        var openApi = await ReadAsync(openApiResponse);

        // Assert
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, outsiderDiscard.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, blankRationale.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, wrongProgramDiscard.StatusCode);
        Assert.Equal(HttpStatusCode.OK, discarded.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, discardedCurrent.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, discardedHistory.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, discardedRevision.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, mcpDiscarded.StatusCode);
        var discardOperation = openApi.GetProperty("paths").GetProperty(
                "/v1/controls/{control_id}/draft/discards/{command_id}")
            .GetProperty("put");
        var discardSchema = discardOperation.GetProperty("requestBody")
            .GetProperty("content").GetProperty("application/json").GetProperty("schema");
        Assert.True(discardSchema.GetProperty("properties").TryGetProperty("expected_revision", out _));
        Assert.True(discardSchema.GetProperty("properties").TryGetProperty("rationale", out _));
        Assert.False(discardSchema.GetProperty("properties").TryGetProperty("tenant_id", out _));
    }

    [Fact]
    public async Task ShouldRecoverDraftProjectionGivenSplitWorkerRestart()
    {
        // Arrange
        var applicationName = $"compliance-control-split-{Guid.NewGuid():N}";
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
            $"control-split-owner-{Guid.NewGuid():N}@example.com");
        var (tenantId, programId) = await CreateProgramAsync(owner);
        await worker.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);

        // Act
        using var created = await owner.ForTenant(tenantId).PutAsJsonAsync("/v1/controls/CC-01", new
        {
            program_id = programId,
            content = Content("Review changes"),
        }, cancellationToken: TestContext.Current.CancellationToken);
        var controlId = (await ReadAsync(created)).GetProperty("control_id").GetString();
        using var lagged = await owner.ForTenant(tenantId).GetAsync($"/v1/controls/{controlId}/draft?program_id={programId}&minimum_revision=1", Xunit.TestContext.Current.CancellationToken);
        using var laggedList = await owner.ForTenant(tenantId).GetAsync($"/v1/controls?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
        using var laggedHistory = await owner.ForTenant(tenantId).GetAsync(
            $"/v1/controls/{controlId}/draft-revisions?program_id={programId}&minimum_control_draft_revision=1", Xunit.TestContext.Current.CancellationToken);
        using var restarted = BuildWorker(applicationName);
        await restarted.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        try
        {
            var projected = await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/controls/{controlId}/draft?program_id={programId}", 1);
            using var exact = await owner.ForTenant(tenantId).GetAsync($"/v1/control-draft-revision?program_id={programId}&control_id={controlId}&revision=1", Xunit.TestContext.Current.CancellationToken);
            using var listed = await owner.ForTenant(tenantId).GetAsync($"/v1/controls?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
            var history = await WaitForHistoryPageAsync(owner.ForTenant(tenantId),
                $"/v1/controls/{controlId}/draft-revisions?program_id={programId}&minimum_control_draft_revision=1");

            // Assert
            Assert.Equal(HttpStatusCode.OK, created.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, lagged.StatusCode);
            Assert.Equal("true", lagged.Headers.GetValues("Portia-Transient").Single());
            Assert.Equal(HttpStatusCode.Conflict, laggedList.StatusCode);
            Assert.Equal("true", laggedList.Headers.GetValues("Portia-Transient").Single());
            Assert.Equal(HttpStatusCode.Conflict, laggedHistory.StatusCode);
            Assert.Equal("true", laggedHistory.Headers.GetValues("Portia-Transient").Single());
            Assert.Equal("draft", projected.GetProperty("status").GetString());
            Assert.Equal(HttpStatusCode.OK, exact.StatusCode);
            Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
            Assert.Single((await ReadAsync(listed)).GetProperty("items").EnumerateArray());
            Assert.Equal([1L], history.GetProperty("items").EnumerateArray()
                .Select(item => item.GetProperty("revision").GetInt64()));
            await restarted.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            using var revisedResponse = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/draft", new
            {
                command_id = Guid.NewGuid(),
                program_id = programId,
                expected_revision = 1,
                content = Content("Review changes monthly"),
            }, cancellationToken: TestContext.Current.CancellationToken);
            using var staleCurrent = await owner.ForTenant(tenantId).GetAsync($"/v1/controls/{controlId}/draft?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
            using var staleList = await owner.ForTenant(tenantId).GetAsync($"/v1/controls?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
            using var staleHistory = await owner.ForTenant(tenantId).GetAsync(
                $"/v1/controls/{controlId}/draft-revisions?program_id={programId}&minimum_control_draft_revision=2", Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, revisedResponse.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, staleCurrent.StatusCode);
            Assert.Equal("true", staleCurrent.Headers.GetValues("Portia-Transient").Single());
            Assert.Equal(HttpStatusCode.Conflict, staleList.StatusCode);
            Assert.Equal("true", staleList.Headers.GetValues("Portia-Transient").Single());
            Assert.Equal(HttpStatusCode.Conflict, staleHistory.StatusCode);
            Assert.Equal("true", staleHistory.Headers.GetValues("Portia-Transient").Single());
            using var resumed = BuildWorker(applicationName);
            await resumed.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            try
            {
                var latest = await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/controls/{controlId}/draft?program_id={programId}", 2);
                var recoveredHistory = await WaitForHistoryPageAsync(owner.ForTenant(tenantId),
                    $"/v1/controls/{controlId}/draft-revisions?program_id={programId}&minimum_control_draft_revision=2");
                Assert.Equal("Review changes monthly", latest.GetProperty("content")
                    .GetProperty("title").GetString());
                Assert.Equal([1L, 2L], recoveredHistory.GetProperty("items").EnumerateArray()
                    .Select(item => item.GetProperty("revision").GetInt64()));
                Assert.Equal("Review changes", recoveredHistory.GetProperty("items")[0]
                    .GetProperty("content").GetProperty("title").GetString());
                Assert.Equal("Review changes monthly", recoveredHistory.GetProperty("items")[1]
                    .GetProperty("content").GetProperty("title").GetString());
            }
            finally
            {
                await resumed.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            }
        }
        finally
        {
            await restarted.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task ShouldRecoverDiscardProjectionGivenSplitWorkerRestart()
    {
        // Arrange
        var applicationName = $"compliance-control-discard-split-{Guid.NewGuid():N}";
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
            $"control-discard-split-owner-{Guid.NewGuid():N}@example.com");
        var (tenantId, programId) = await CreateProgramAsync(owner);
        await worker.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);

        // Act
        using var created = await owner.ForTenant(tenantId).PutAsJsonAsync("/v1/controls/CC-DISCARD-01", new
        {
            program_id = programId,
            content = Content("Review deployment changes"),
        }, cancellationToken: TestContext.Current.CancellationToken);
        var controlId = (await ReadAsync(created)).GetProperty("control_id").GetString();
        using var restarted = BuildWorker(applicationName);
        await restarted.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        try
        {
            _ = await WaitForRevisionAsync(owner.ForTenant(tenantId), $"/v1/controls/{controlId}/draft?program_id={programId}", 1);
            await restarted.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            using var discarded = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/draft/discards/{Guid.NewGuid()}", new
            {
                program_id = programId,
                expected_revision = 1,
                rationale = "This control was created in the wrong program.",
            }, cancellationToken: TestContext.Current.CancellationToken);
            using var sourceHidden = await owner.ForTenant(tenantId).GetAsync($"/v1/controls/{controlId}/draft?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
            using var laggedList = await owner.ForTenant(tenantId).GetAsync($"/v1/controls?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
            using var resumed = BuildWorker(applicationName);
            await resumed.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            try
            {
                var empty = await WaitForEmptyControlListAsync(owner.ForTenant(tenantId), $"/v1/controls?program_id={programId}");

                // Assert
                Assert.Equal(HttpStatusCode.OK, created.StatusCode);
                Assert.Equal(HttpStatusCode.OK, discarded.StatusCode);
                Assert.Equal(HttpStatusCode.NotFound, sourceHidden.StatusCode);
                Assert.Equal(HttpStatusCode.Conflict, laggedList.StatusCode);
                Assert.Equal("true", laggedList.Headers.GetValues("Portia-Transient").Single());
                Assert.Empty(empty.GetProperty("items").EnumerateArray());
            }
            finally
            {
                await resumed.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            }
        }
        finally
        {
            await restarted.StopAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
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

    static object Content(string title) => new
    {
        title,
        objective = "Ensure access is reviewed",
        description = "People with privileged access are reviewed.",
        implementation_narrative = "The security lead reviews the access listing.",
        expected_evidence_descriptions = new[] { "Review record", "Access listing" },
    };

    static object DeclaredContent(string title) => new
    {
        title,
        objective = "Ensure access is reviewed",
        description = "People with privileged access are reviewed.",
        implementation_narrative = "The security lead reviews the access listing.",
        expected_evidence_descriptions = new[] { "Review record", "Access listing" },
        owner_reference = " Security lead ",
        applicability = new[]
        {
            new
            {
                entry_id = Guid.NewGuid(),
                subject_type = "risk",
                subject = "Privileged access",
                governed_record_id = (Guid?)null,
                rationale = "Treatment is pending.",
                unresolved = true,
            },
        },
    };

    static object GovernedApplicationContent(string title, Guid applicationId) => new
    {
        title,
        objective = "Ensure access is reviewed",
        description = "People with privileged access are reviewed.",
        implementation_narrative = "The security lead reviews the access listing.",
        expected_evidence_descriptions = new[] { "Review record", "Access listing" },
        applicability = new[]
        {
            new
            {
                entry_id = Guid.NewGuid(),
                subject_type = "application",
                subject = "GitHub",
                governed_record_id = applicationId,
                rationale = "Access is administered there.",
                unresolved = false,
            },
        },
    };

    static async Task<(Guid TenantId, Guid ProgramId)> CreateProgramAsync(HttpClient owner)
    {
        using var tenant = await owner.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
        {
            name = "Control draft tenant",
            slug = $"control-{Guid.NewGuid():N}"[..24],
        });
        Assert.Equal(HttpStatusCode.Created, tenant.StatusCode);
        var tenantId = Guid.Parse((await ReadAsync(tenant)).GetProperty("tenant_id").GetString()!);
        return (tenantId, await CreateProgramForTenantAsync(owner, tenantId));
    }

    static async Task<Guid> CreateProgramForTenantAsync(HttpClient owner, Guid tenantId)
    {
        await TeamAuthorityE2ESupport.WaitForFounderAdministrationAsync(owner, tenantId);
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var program = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/programs/{Uuid.CreateVersion4()}", new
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
            {
                var programId = Guid.Parse((await ReadAsync(program))
                    .GetProperty("program_id").GetString()!);
                return programId;
            }
            Assert.True(program.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                await program.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }
        throw new TimeoutException("Program creation never became authorized after tenant bootstrap.");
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
        throw new TimeoutException("The control draft projection did not catch up.");
    }

    static async Task<JsonElement> WaitForHistoryPageAsync(TenantHttpClient client, string path)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync(path);
            if (response.StatusCode == HttpStatusCode.OK)
                return await ReadAsync(response);
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("true", response.Headers.GetValues("Portia-Transient").Single());
            await Task.Delay(250);
        }
        throw new TimeoutException("The control draft history projection did not catch up.");
    }

    static async Task<JsonElement> WaitForEmptyControlListAsync(TenantHttpClient client, string path)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync(path);
            if (response.StatusCode == HttpStatusCode.OK)
                return await ReadAsync(response);
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("true", response.Headers.GetValues("Portia-Transient").Single());
            await Task.Delay(250);
        }
        throw new TimeoutException("The control draft list projection did not catch up after discard.");
    }

    static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        (await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync()))
        .RootElement.Clone();
}
