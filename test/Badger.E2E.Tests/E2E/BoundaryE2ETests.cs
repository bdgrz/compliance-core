using Badger.Features.Boundaries.Projections;
using Badger.Features.Programs.Projections;
using Microsoft.AspNetCore.Hosting;
using Badger.Tests.Testing;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using Cntryl.Fitz;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.History;
using Badger.Features.Boundaries.Readers;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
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
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Services;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Tests.Features.AccessControl.Tests;
using Badger;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Boundaries.Aggregates;
using Badger.Features.Boundaries.Handlers;
using Badger.Features.Boundaries.Models;
using Badger.Features.Boundaries.Queries;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Incidents.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Work.Commands;
using Badger.Features.Workforce.Aggregates;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class BoundaryE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldProjectTenantScopedDraftGivenBoundaryCreationAndRevision(bool splitHosts)
    {
        // Arrange
        var applicationName = $"compliance-boundary-sod-{Guid.NewGuid():N}";
        using var worker = splitHosts ? BuildWorker(applicationName) : null;
        if (worker is not null)
            await worker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        await using var factory = E2EAppFactory.Create(broker, applicationName);
        var priorHostMode = TestHostMode.Current;
        HttpClient ownerClient;
        HttpClient outsiderClient;
        try
        {
            TestHostMode.Set(splitHosts ? "api" : "in-process");
            ownerClient = factory.CreateClient();
            outsiderClient = factory.CreateClient();
        }
        finally
        {
            TestHostMode.Set(priorHostMode);
        }
        using var owner = ownerClient;
        using var outsider = outsiderClient;
        var ownerId = await TenantInvitationTestSupport.LoginAsync(owner,
            $"boundary-owner-{Guid.NewGuid():N}@example.com");
        await TenantInvitationTestSupport.LoginAsync(outsider,
            $"boundary-outsider-{Guid.NewGuid():N}@example.com");

        // Act
        using var tenantResponse = await owner.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
        {
            name = "Boundary E2E",
            slug = $"boundary-{Guid.NewGuid():N}"[..24],
        }, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Created, tenantResponse.StatusCode);
        var tenant = await tenantResponse.Content.ReadFromJsonAsync<TenantDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.NotNull(tenant);
        await WaitForFounderAdministrationAsync(owner, tenant.TenantId, ownerId);
        await TeamAuthorityE2ESupport.WaitForFounderAdministrationAsync(owner, tenant.TenantId);
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        ProgramDocument? program = null;
        string? lastBootstrapResponse = null;
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/programs/{Uuid.CreateVersion4()}", new
            {
                name = "Readiness program",
                plan = new
                {
                    target_readiness_date = "2027-01-31",
                    target_type_i_as_of_date = "2027-03-31",
                    target_type_ii_start_date = "2027-04-01",
                    target_type_ii_end_date = "2028-03-31",
                    readiness_advisor = "Advisor",
                    audit_firm = (string?)null,
                },
            }, cancellationToken: TestContext.Current.CancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                program = await response.Content.ReadFromJsonAsync<ProgramDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                break;
            }
            lastBootstrapResponse = $"{(int)response.StatusCode} " +
                                    await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                lastBootstrapResponse);
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.True(program is not null,
            $"Program creation remained unavailable after tenant bootstrap; last response: {lastBootstrapResponse}");
        Assert.NotNull(program);
        var entryId = Uuid.CreateVersion4();
        var content = new
        {
            statement = "Service A handles customer work.",
            engagement_stage = "readiness",
            trust_services_categories = new[] { "security" },
            entries = new[]
            {
                new
                {
                    entry_id = entryId.ToString(),
                    kind = "inclusion",
                    subject_type = "service",
                    subject = "Service A",
                    governed_record_id = (string?)null,
                    owner_reference = "Compliance lead",
                    rationale = "It processes customer data.",
                    unresolved = true,
                },
            },
        };
        BoundaryRegistrationDocument? registration = null;
        deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/programs/{program.ProgramId}/boundary", new { content }, Xunit.TestContext.Current.CancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                registration = await response.Content.ReadFromJsonAsync<BoundaryRegistrationDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                break;
            }
            Assert.True(response.StatusCode == HttpStatusCode.NotFound,
                await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.NotNull(registration);
        BoundaryDocument? projected = null;
        deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/boundaries/{registration.BoundaryId}", Xunit.TestContext.Current.CancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                projected = await response.Content.ReadFromJsonAsync<BoundaryDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                if (projected?.Draft?.Revision == 1)
                    break;
            }
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.Equal(registration.DraftVersionId, projected?.Draft?.VersionId);
        Assert.Equal(1, projected?.Revision);
        Assert.Equal("Service A handles customer work.", projected?.Draft?.Content.Statement);
        using var currentRevision = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/boundaries/{registration.BoundaryId}?minimum_revision=1", Xunit.TestContext.Current.CancellationToken);
        using var futureRevision = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/boundaries/{registration.BoundaryId}?minimum_revision=2", Xunit.TestContext.Current.CancellationToken);
        using var invalidRevision = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/boundaries/{registration.BoundaryId}?minimum_revision=0", Xunit.TestContext.Current.CancellationToken);
        using var missingRevision = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/boundaries/{Uuid.CreateVersion4()}?minimum_revision=1", Xunit.TestContext.Current.CancellationToken);
        using var deniedRevision = await outsider.ForTenant(tenant.TenantId).GetAsync($"/v1/boundaries/{registration.BoundaryId}?minimum_revision=1", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, currentRevision.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, futureRevision.StatusCode);
        Assert.Contains("source has not reached revision 2",
            await futureRevision.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, invalidRevision.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingRevision.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deniedRevision.StatusCode);
        using var programBoundaries = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/boundaries?program_id={program.ProgramId}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, programBoundaries.StatusCode);
        var boundaryList = await programBoundaries.Content
            .ReadFromJsonAsync<BoundaryPageDocument>(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(registration.BoundaryId,
            Assert.Single(boundaryList?.Items ?? []).BoundaryId);
        using var deniedList = await outsider.ForTenant(tenant.TenantId).GetAsync($"/v1/boundaries?program_id={program.ProgramId}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, deniedList.StatusCode);
        // A program has one boundary, so the unsupported link is tried on a program that has none.
        using var secondProgramResponse = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/programs/{Uuid.CreateVersion4()}", new
        {
            name = "Program without a boundary",
            plan = new
            {
                target_readiness_date = "2027-01-31",
                target_type_i_as_of_date = "2027-03-31",
                target_type_ii_start_date = "2027-04-01",
                target_type_ii_end_date = "2028-03-31",
                readiness_advisor = "Advisor",
                audit_firm = (string?)null,
            },
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, secondProgramResponse.StatusCode);
        var secondProgram = await secondProgramResponse.Content.ReadFromJsonAsync<ProgramDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.NotNull(secondProgram);
        var unsupportedRequest = new
        {
            content = new
            {
                content.statement,
                content.engagement_stage,
                content.trust_services_categories,
                entries = new[]
                {
                    new
                    {
                        entry_id = Uuid.CreateVersion4().ToString(),
                        kind = "inclusion",
                        subject_type = "service",
                        subject = "Unverified service",
                        governed_record_id = Uuid.CreateVersion4().ToString(),
                        owner_reference = "Compliance lead",
                        rationale = "Claimed as governed without an inventory.",
                        unresolved = false,
                    },
                },
            },
        };
        HttpStatusCode unsupportedGovernedLink;
        deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        do
        {
            using var response = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/programs/{secondProgram.ProgramId}/boundary", unsupportedRequest, Xunit.TestContext.Current.CancellationToken);
            unsupportedGovernedLink = response.StatusCode;
            if (unsupportedGovernedLink == HttpStatusCode.NotFound)
                await Task.Delay(250, TestContext.Current.CancellationToken);
        } while (unsupportedGovernedLink == HttpStatusCode.NotFound && DateTimeOffset.UtcNow < deadline);
        Assert.Equal(HttpStatusCode.Conflict, unsupportedGovernedLink);
        using var initialPreviewResponse = await owner.ForTenant(tenant.TenantId).GetAsync(
            $"/v1/boundary-versions/{registration.DraftVersionId}/impact?boundary_id={registration.BoundaryId}&expected_revision=1", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, initialPreviewResponse.StatusCode);
        var initialPreview = await initialPreviewResponse.Content
            .ReadFromJsonAsync<BoundaryImpactPreviewDocument>(cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(initialPreview?.Complete);
        Assert.Contains(initialPreview?.Changes ?? [], change =>
            change.Field == "scope_entry" && change.ChangeType == "added");
        using var deniedPreview = await outsider.ForTenant(tenant.TenantId).GetAsync(
            $"/v1/boundary-versions/{registration.DraftVersionId}/impact?boundary_id={registration.BoundaryId}&expected_revision=1", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, deniedPreview.StatusCode);

        using var deniedRead = await outsider.ForTenant(tenant.TenantId).GetAsync($"/v1/boundaries/{registration.BoundaryId}", Xunit.TestContext.Current.CancellationToken);
        using var missingRead = await outsider.ForTenant(tenant.TenantId).GetAsync($"/v1/boundaries/{Uuid.CreateVersion4()}", Xunit.TestContext.Current.CancellationToken);
        using var deniedCreate = await outsider.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/programs/{program.ProgramId}/boundary", new { content }, Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, deniedRead.StatusCode);
        Assert.Equal(missingRead.StatusCode, deniedRead.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deniedCreate.StatusCode);

        using var revised = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/boundary-versions/{registration.DraftVersionId}/content", new
        {
            command_id = Guid.NewGuid(),
            boundary_id = registration.BoundaryId,
            expected_revision = 1,
            content = new
            {
                statement = "Service A and its provider are in scope.",
                content.engagement_stage,
                content.trust_services_categories,
                content.entries,
            },
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, revised.StatusCode);
        using var stale = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/boundary-versions/{registration.DraftVersionId}/content", new
        {
            command_id = Guid.NewGuid(),
            boundary_id = registration.BoundaryId,
            expected_revision = 1,
            content,
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        var currentVersionDetail = $"Current draft version: {registration.DraftVersionId}; revision: 2.";
        Assert.Contains(currentVersionDetail, await stale.Content.ReadAsStringAsync(TestContext.Current.CancellationToken),
            StringComparison.Ordinal);
        await using (var mcp = await McpScenario.ConnectAsync(owner,
                         new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
        {
            var staleMcp = await mcp.When("bdgrz.boundary.draft.revise",
                new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenant.TenantId,
                    ["boundary_id"] = registration.BoundaryId,
                    ["command_id"] = Uuid.CreateVersion4().ToString(),
                    ["draft_version_id"] = registration.DraftVersionId,
                    ["expected_revision"] = 1,
                    ["content"] = content,
                }, Xunit.TestContext.Current.CancellationToken).ExpectFailure("Conflict");
            Assert.Contains(currentVersionDetail, Assert.IsType<JsonElement>(
                staleMcp.Error).GetProperty("message").GetString(),
                StringComparison.Ordinal);
        }
        using var deniedRevise = await outsider.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/boundary-versions/{registration.DraftVersionId}/content", new
        {
            command_id = Guid.NewGuid(),
            boundary_id = registration.BoundaryId,
            expected_revision = 2,
            content,
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, deniedRevise.StatusCode);
        deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/boundaries/{registration.BoundaryId}", Xunit.TestContext.Current.CancellationToken);
            projected = await response.Content.ReadFromJsonAsync<BoundaryDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            if (projected?.Draft?.Revision == 2)
                break;
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.Equal(2, projected?.Draft?.Revision);
        Assert.Equal(2, projected?.Revision);
        using var revisedRevision = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/boundaries/{registration.BoundaryId}?minimum_revision=2", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, revisedRevision.StatusCode);
        Assert.Equal("Service A and its provider are in scope.", projected?.Draft?.Content.Statement);
        using var stalePreview = await owner.ForTenant(tenant.TenantId).GetAsync(
            $"/v1/boundary-versions/{registration.DraftVersionId}/impact?boundary_id={registration.BoundaryId}&expected_revision=1", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, stalePreview.StatusCode);
        using var reviewedPreviewResponse = await owner.ForTenant(tenant.TenantId).GetAsync(
            $"/v1/boundary-versions/{registration.DraftVersionId}/impact?boundary_id={registration.BoundaryId}&expected_revision=2", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, reviewedPreviewResponse.StatusCode);
        var reviewedPreview = await reviewedPreviewResponse.Content
            .ReadFromJsonAsync<BoundaryImpactPreviewDocument>(cancellationToken: TestContext.Current.CancellationToken);
        Assert.NotNull(reviewedPreview);

        using var selfReview = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/boundaries/{registration.BoundaryId}/drafts/{registration.DraftVersionId}/reviews/{Guid.NewGuid()}", new
        {
            expected_revision = 2,
            outcome = "accept",
            rationale = "The boundary is complete.",
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, selfReview.StatusCode);

        deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        var reviewerEmail = $"boundary-reviewer-{Guid.NewGuid():N}@example.com";
        var invitationId = Uuid.CreateVersion4();
        using var invitation = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/invitations/{invitationId}", new { email_address = reviewerEmail, affiliation = "client_personnel", administrator = false }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, invitation.StatusCode);
        var delivery = splitHosts
            ? worker!.Services.GetRequiredService<MockTenantInvitationDelivery>()
            : factory.Services.GetRequiredService<MockTenantInvitationDelivery>();
        string? token = null;
        while (DateTimeOffset.UtcNow < deadline &&
               !delivery.TryGetLatest(Uuid.Parse(tenant.TenantId, CultureInfo.InvariantCulture),
                   reviewerEmail, out token))
            await Task.Delay(250, TestContext.Current.CancellationToken);
        Assert.NotNull(token);
        using var reviewer = factory.CreateClient();
        var reviewerId = await TenantInvitationTestSupport.LoginAsync(reviewer, reviewerEmail);
        await TenantInvitationTestSupport.VerifyEmailAsync(factory, reviewer, reviewerId, reviewerEmail,
            splitHosts ? worker!.Services.GetRequiredService<MockEmailChallengeDelivery>() : null);
        using var accepted = await reviewer.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/invitations/{invitationId}/acceptance", new { email_address = reviewerEmail, token }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);

        var tenantId = Uuid.Parse(tenant.TenantId, CultureInfo.InvariantCulture);
        var reviewerMemberId = RbacIds.Member(tenantId,
            Uuid.Parse(reviewerId, CultureInfo.InvariantCulture));
        using var assigned = await MembershipRequests.AssignTeamMemberAsync(
            worker?.Services ?? factory.Services, owner, tenantId, BuiltInRbac.PowerUsersTeamId(tenantId), reviewerMemberId);
        Assert.Equal(HttpStatusCode.OK, assigned.StatusCode);
        using var assignedAdmin = await MembershipRequests.AssignTeamMemberAsync(
            worker?.Services ?? factory.Services, owner, tenantId, BuiltInRbac.AdministratorsTeamId(tenantId), reviewerMemberId);
        Assert.Equal(HttpStatusCode.OK, assignedAdmin.StatusCode);
        await TeamAuthorityE2ESupport.WaitForPowerUsersTeamRoleAsync(owner, tenantId);

        deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        var waiverRequest = new
        {
            scope = new
            {
                record_type = "boundary",
                record_id = registration.BoundaryId,
                version_id = registration.DraftVersionId,
                revision = 2,
                action = "review",
            },
            beneficiary_user_id = ownerId,
            rationale = "No other qualified reviewer is available this week.",
            expires_at = DateTimeOffset.UtcNow.AddDays(1),
        };
        using var deniedWaiverRequest = await outsider.ForTenant(tenant.TenantId).PostAsJsonAsync("/v1/separation-of-duties-waivers", waiverRequest, Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, deniedWaiverRequest.StatusCode);
        using var waiverResponse = await owner.ForTenant(tenant.TenantId).PostAsJsonAsync("/v1/separation-of-duties-waivers", waiverRequest, Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, waiverResponse.StatusCode);
        var waiver = await waiverResponse.Content.ReadFromJsonAsync<WaiverDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.NotNull(waiver);
        using var requesterApprovalAttempt = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync(
            $"/v1/separation-of-duties-waivers/{waiver.WaiverId}/approval", new { }, Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, requesterApprovalAttempt.StatusCode);
        HttpResponseMessage? approvedWaiver = null;
        while (DateTimeOffset.UtcNow < deadline)
        {
            approvedWaiver = await reviewer.ForTenant(tenant.TenantId).PutAsJsonAsync(
                $"/v1/separation-of-duties-waivers/{waiver.WaiverId}/approval", new { }, Xunit.TestContext.Current.CancellationToken);
            if (approvedWaiver.StatusCode == HttpStatusCode.OK)
                break;
            var failure = $"{(int)approvedWaiver.StatusCode} " +
                          await approvedWaiver.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.True(approvedWaiver.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound,
                failure);
            approvedWaiver.Dispose();
            approvedWaiver = null;
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.NotNull(approvedWaiver);
        WaiverDocument? approvedWaiverView;
        using (approvedWaiver!)
        {
            Assert.Equal(HttpStatusCode.OK, approvedWaiver.StatusCode);
            approvedWaiverView = await approvedWaiver.Content.ReadFromJsonAsync<WaiverDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        }
        Assert.Equal("active", approvedWaiverView?.Status);
        using var waiverRead = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/separation-of-duties-waivers/{waiver.WaiverId}", Xunit.TestContext.Current.CancellationToken);
        using var deniedWaiverRead = await outsider.ForTenant(tenant.TenantId).GetAsync($"/v1/separation-of-duties-waivers/{waiver.WaiverId}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, waiverRead.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deniedWaiverRead.StatusCode);

        var assignmentRequest = new
        {
            member_user_id = ownerId,
            record_type = "boundary",
            record_id = registration.BoundaryId,
            version_id = registration.DraftVersionId,
            scope_revision = 2,
            effective_from = DateTimeOffset.UtcNow.AddMinutes(-1),
            effective_until = (DateTimeOffset?)null,
        };
        using var ownerWorkAssignment = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/responsibilities/{Guid.NewGuid()}", new
        {
            assignmentRequest.member_user_id,
            type = "control_owner",
            assignmentRequest.record_type,
            assignmentRequest.record_id,
            assignmentRequest.version_id,
            assignmentRequest.scope_revision,
            assignmentRequest.effective_from,
            assignmentRequest.effective_until,
            separation_of_duties_waiver_ids = Array.Empty<string>(),
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, ownerWorkAssignment.StatusCode);
        ResponsibilitySetDocument? responsibilitySet = null;
        deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/responsibilities?record_type=boundary&record_id={registration.BoundaryId}&version_id={registration.DraftVersionId}&scope_revision=2", Xunit.TestContext.Current.CancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                responsibilitySet = await response.Content.ReadFromJsonAsync<ResponsibilitySetDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                if (responsibilitySet?.Revision >= 1)
                    break;
            }
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.Equal(1, responsibilitySet?.Revision);
        Assert.Single(responsibilitySet?.Assignments ?? []);
        using var deniedResponsibilityList = await outsider.ForTenant(tenant.TenantId).GetAsync($"/v1/responsibilities?record_type=boundary&record_id={registration.BoundaryId}&version_id={registration.DraftVersionId}&scope_revision=2", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, deniedResponsibilityList.StatusCode);
        using var reviewerWorkAssignment = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/responsibilities/{Guid.NewGuid()}", new
        {
            member_user_id = reviewerId,
            type = "control_owner",
            assignmentRequest.record_type,
            assignmentRequest.record_id,
            assignmentRequest.version_id,
            assignmentRequest.scope_revision,
            assignmentRequest.effective_from,
            assignmentRequest.effective_until,
            separation_of_duties_waiver_ids = Array.Empty<string>(),
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, reviewerWorkAssignment.StatusCode);
        deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/responsibilities?record_type=boundary&record_id={registration.BoundaryId}&version_id={registration.DraftVersionId}&scope_revision=2", Xunit.TestContext.Current.CancellationToken);
            responsibilitySet = await response.Content.ReadFromJsonAsync<ResponsibilitySetDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            if (responsibilitySet?.Revision >= 2)
                break;
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.Equal(2, responsibilitySet?.Revision);
        var reviewerWorkAssignmentView = Assert.Single(responsibilitySet?.Assignments ?? [],
            item => item.MemberId == reviewerMemberId.ToString());
        using var previewResponse = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/responsibilities/conflict-preview?member_user_id={reviewerId}&type=assigned_reviewer&record_type=boundary&record_id={registration.BoundaryId}&version_id={registration.DraftVersionId}&scope_revision=2&effective_from={Uri.EscapeDataString(DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture))}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, previewResponse.StatusCode);
        var preview = await previewResponse.Content.ReadFromJsonAsync<ResponsibilityConflictPreviewDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.Equal("self_review", Assert.Single(preview?.Conflicts ?? []).Kind);
        using var deniedResponsibilityPreview = await outsider.ForTenant(tenant.TenantId).GetAsync($"/v1/responsibilities/conflict-preview?member_user_id={reviewerId}&type=assigned_reviewer&record_type=boundary&record_id={registration.BoundaryId}&version_id={registration.DraftVersionId}&scope_revision=2&effective_from={Uri.EscapeDataString(DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture))}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, deniedResponsibilityPreview.StatusCode);
        await using (var mcp = await McpScenario.ConnectAsync(owner,
                         new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
        {
            _ = await mcp.When("bdgrz.responsibilities.conflicts.preview",
                new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenant.TenantId,
                    ["member_user_id"] = reviewerId,
                    ["type"] = "assigned_reviewer",
                    ["record_type"] = "boundary",
                    ["record_id"] = registration.BoundaryId,
                    ["version_id"] = registration.DraftVersionId,
                    ["scope_revision"] = 2,
                    ["effective_from"] = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
        }
        using var deniedReviewerSelfReview = await reviewer.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/boundaries/{registration.BoundaryId}/drafts/{registration.DraftVersionId}/reviews/{Guid.NewGuid()}", new
        {
            expected_revision = 2,
            outcome = "accept",
            rationale = "A reviewer with a work responsibility must be blocked.",
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, deniedReviewerSelfReview.StatusCode);
        using var revokeReviewerWork = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/responsibilities/{reviewerWorkAssignmentView.AssignmentId}/revocations/{Guid.NewGuid()}", new
        {
            record_type = "boundary",
            record_id = registration.BoundaryId,
            version_id = registration.DraftVersionId,
            scope_revision = 2,
            reason = "The temporary work responsibility is complete.",
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, revokeReviewerWork.StatusCode);
        deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/responsibilities?record_type=boundary&record_id={registration.BoundaryId}&version_id={registration.DraftVersionId}&scope_revision=2", Xunit.TestContext.Current.CancellationToken);
            responsibilitySet = await response.Content.ReadFromJsonAsync<ResponsibilitySetDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            if (responsibilitySet?.Revision >= 3)
                break;
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.Equal(3, responsibilitySet?.Revision);

        using var waivedSelfReview = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/boundaries/{registration.BoundaryId}/drafts/{registration.DraftVersionId}/reviews/{Guid.NewGuid()}", new
        {
            expected_revision = 2,
            outcome = "accept",
            rationale = "The exact revision was self-reviewed under the approved waiver.",
            separation_of_duties_waiver_id = waiver.WaiverId,
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, waivedSelfReview.StatusCode);
        BoundaryDecisionDocument? waivedDecision = null;
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/boundaries/{registration.BoundaryId}", Xunit.TestContext.Current.CancellationToken);
            var view = await response.Content.ReadFromJsonAsync<BoundaryDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            waivedDecision = view?.LatestDecision;
            if (waivedDecision?.SeparationOfDutiesWaived == true)
                break;
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.NotNull(waivedDecision);
        Assert.Equal(waiver.WaiverId, waivedDecision.SeparationOfDutiesWaiverId);

        using var ownerReviewAssignment = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/responsibilities/{Guid.NewGuid()}", new
        {
            assignmentRequest.member_user_id,
            type = "assigned_reviewer",
            assignmentRequest.record_type,
            assignmentRequest.record_id,
            assignmentRequest.version_id,
            assignmentRequest.scope_revision,
            assignmentRequest.effective_from,
            assignmentRequest.effective_until,
            separation_of_duties_waiver_ids = new[] { waiver.WaiverId },
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, ownerReviewAssignment.StatusCode);
        deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/responsibilities?record_type=boundary&record_id={registration.BoundaryId}&version_id={registration.DraftVersionId}&scope_revision=2", Xunit.TestContext.Current.CancellationToken);
            responsibilitySet = await response.Content.ReadFromJsonAsync<ResponsibilitySetDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            if (responsibilitySet?.Revision >= 4)
                break;
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.Equal(4, responsibilitySet?.Revision);
        var assignedReviewer = Assert.Single(responsibilitySet?.Assignments ?? [],
            item => item.Type == "assigned_reviewer");
        Assert.Equal(waiver.WaiverId, Assert.Single(assignedReviewer.SeparationOfDutiesWaiverIds));
        using var revokeResponsibility = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/responsibilities/{assignedReviewer.AssignmentId}/revocations/{Guid.NewGuid()}", new
        {
            record_type = "boundary",
            record_id = registration.BoundaryId,
            version_id = registration.DraftVersionId,
            scope_revision = 2,
            reason = "Review is complete.",
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, revokeResponsibility.StatusCode);
        deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/responsibilities?record_type=boundary&record_id={registration.BoundaryId}&version_id={registration.DraftVersionId}&scope_revision=2", Xunit.TestContext.Current.CancellationToken);
            responsibilitySet = await response.Content.ReadFromJsonAsync<ResponsibilitySetDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            if (responsibilitySet?.Revision >= 5)
                break;
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.Equal(5, responsibilitySet?.Revision);
        Assert.Equal("Review is complete.", Assert.Single(responsibilitySet?.Assignments ?? [],
            item => item.AssignmentId == assignedReviewer.AssignmentId).RevocationReason);

        var competingWrites = await Task.WhenAll(
            owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/responsibilities/{Guid.NewGuid()}", new
            {
                member_user_id = reviewerId,
                type = "control_owner",
                record_type = "boundary",
                record_id = registration.BoundaryId,
                version_id = registration.DraftVersionId,
                scope_revision = 2,
                effective_from = DateTimeOffset.UtcNow.AddMinutes(-1),
                effective_until = (DateTimeOffset?)null,
                separation_of_duties_waiver_ids = Array.Empty<string>(),
            }, Xunit.TestContext.Current.CancellationToken),
            owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/responsibilities/{Guid.NewGuid()}", new
            {
                member_user_id = reviewerId,
                type = "assigned_reviewer",
                record_type = "boundary",
                record_id = registration.BoundaryId,
                version_id = registration.DraftVersionId,
                scope_revision = 2,
                effective_from = DateTimeOffset.UtcNow.AddMinutes(-1),
                effective_until = (DateTimeOffset?)null,
                separation_of_duties_waiver_ids = Array.Empty<string>(),
            }, Xunit.TestContext.Current.CancellationToken));
        Assert.Single(competingWrites, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(competingWrites, response => response.StatusCode == HttpStatusCode.Conflict);
        foreach (var response in competingWrites)
            response.Dispose();
        deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/responsibilities?record_type=boundary&record_id={registration.BoundaryId}&version_id={registration.DraftVersionId}&scope_revision=2", Xunit.TestContext.Current.CancellationToken);
            responsibilitySet = await response.Content.ReadFromJsonAsync<ResponsibilitySetDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            if (responsibilitySet?.Revision >= 6)
                break;
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.Equal(6, responsibilitySet?.Revision);
        Assert.Equal(4, responsibilitySet?.Assignments.Count);
        var concurrentReviewerAssignment = Assert.Single(responsibilitySet?.Assignments ?? [],
            item => item.MemberId == reviewerMemberId.ToString() && item.RevocationReason is null);
        using var revokeConcurrentAssignment = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/responsibilities/{concurrentReviewerAssignment.AssignmentId}/revocations/{Guid.NewGuid()}", new
        {
            record_type = "boundary",
            record_id = registration.BoundaryId,
            version_id = registration.DraftVersionId,
            scope_revision = 2,
            reason = "The concurrent responsibility decision is complete.",
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, revokeConcurrentAssignment.StatusCode);
        deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/responsibilities?record_type=boundary&record_id={registration.BoundaryId}&version_id={registration.DraftVersionId}&scope_revision=2", Xunit.TestContext.Current.CancellationToken);
            responsibilitySet = await response.Content.ReadFromJsonAsync<ResponsibilitySetDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            if (responsibilitySet?.Revision >= 7)
                break;
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.Equal(7, responsibilitySet?.Revision);

        HttpResponseMessage? reviewed = null;
        deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            reviewed = await reviewer.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/boundaries/{registration.BoundaryId}/drafts/{registration.DraftVersionId}/reviews/{Guid.NewGuid()}", new
            {
                expected_revision = 2,
                outcome = "accept",
                rationale = "The scope statement identifies the service and owner.",
            }, cancellationToken: TestContext.Current.CancellationToken);
            if (reviewed.StatusCode == HttpStatusCode.OK)
                break;
            var failure = $"{(int)reviewed.StatusCode} {await reviewed.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)}";
            Assert.True(reviewed.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound, failure);
            reviewed.Dispose();
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.NotNull(reviewed);
        using (reviewed)
            Assert.True(reviewed.StatusCode == HttpStatusCode.OK,
                $"Expected review to succeed after the concurrent responsibility was revoked; " +
                $"received {(int)reviewed.StatusCode} {await reviewed.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)}");

        BoundaryDecisionDocument? decision = null;
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/boundaries/{registration.BoundaryId}", Xunit.TestContext.Current.CancellationToken);
            var view = await response.Content.ReadFromJsonAsync<BoundaryDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            decision = view?.LatestDecision;
            if (decision?.Outcome == "accept" && decision.DecisionId != waivedDecision.DecisionId)
                break;
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.NotNull(decision);
        using var selfApproval = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/boundaries/{registration.BoundaryId}/drafts/{registration.DraftVersionId}/approvals/{Guid.NewGuid()}", new
        {
            expected_revision = 2,
            accepted_review_decision_id = decision.DecisionId,
            effective_from = "2027-01-01",
            rationale = "Approved for readiness.",
            impact_digest = reviewedPreview.Digest,
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, selfApproval.StatusCode);
        using var staleImpact = await reviewer.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/boundaries/{registration.BoundaryId}/drafts/{registration.DraftVersionId}/approvals/{Guid.NewGuid()}", new
        {
            expected_revision = 2,
            accepted_review_decision_id = decision.DecisionId,
            effective_from = "2027-01-01",
            rationale = "Approved for readiness.",
            impact_digest = "stale",
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, staleImpact.StatusCode);
        using var approved = await reviewer.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/boundaries/{registration.BoundaryId}/drafts/{registration.DraftVersionId}/approvals/{Guid.NewGuid()}", new
        {
            expected_revision = 2,
            accepted_review_decision_id = decision.DecisionId,
            effective_from = "2027-01-01",
            rationale = "Approved for readiness.",
            impact_digest = reviewedPreview.Digest,
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/boundaries/{registration.BoundaryId}", Xunit.TestContext.Current.CancellationToken);
            projected = await response.Content.ReadFromJsonAsync<BoundaryDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            if (projected?.LatestApprovedVersion?.Status == "approved")
                break;
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.Null(projected?.Draft);
        Assert.Equal(registration.DraftVersionId, projected?.LatestApprovedVersion?.VersionId);
        var approvedBoundaryRevision = projected!.Revision;
        using var versionResponse = await owner.ForTenant(tenant.TenantId).GetAsync(
            $"/v1/boundary-versions/{registration.DraftVersionId}?boundary_id={registration.BoundaryId}&minimum_boundary_revision={approvedBoundaryRevision}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, versionResponse.StatusCode);
        var version = await versionResponse.Content.ReadFromJsonAsync<BoundaryVersionDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.Equal("approved", version?.Status);
        Assert.Equal("2027-01-01", version?.EffectiveFrom);
        Assert.Equal("Service A and its provider are in scope.", version?.Content.Statement);
        using var versionsResponse = await owner.ForTenant(tenant.TenantId).GetAsync(
            $"/v1/boundary-versions?boundary_id={registration.BoundaryId}&minimum_boundary_revision={approvedBoundaryRevision}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, versionsResponse.StatusCode);
        var versions = await versionsResponse.Content.ReadFromJsonAsync<BoundaryVersionPageDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(registration.DraftVersionId, Assert.Single(versions?.Items ?? []).VersionId);
        using var effective = await owner.ForTenant(tenant.TenantId).GetAsync(
            $"/v1/boundaries/{registration.BoundaryId}/effective-version?effective_on=2027-01-01&minimum_boundary_revision={approvedBoundaryRevision}", Xunit.TestContext.Current.CancellationToken);
        Assert.True(effective.StatusCode == HttpStatusCode.OK,
            await effective.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var effectiveVersion = await effective.Content.ReadFromJsonAsync<BoundaryVersionDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(registration.DraftVersionId, effectiveVersion?.VersionId);
        foreach (var route in new[]
                 {
                     $"/v1/boundary-versions/{registration.DraftVersionId}?boundary_id={registration.BoundaryId}",
                     $"/v1/boundary-versions?boundary_id={registration.BoundaryId}",
                     $"/v1/boundaries/{registration.BoundaryId}/effective-version?effective_on=2027-01-01",
                 })
        {
            using var future = await owner.ForTenant(tenant.TenantId).GetAsync(route +
                $"&minimum_boundary_revision={approvedBoundaryRevision + 1}", Xunit.TestContext.Current.CancellationToken);
            using var invalid = await owner.ForTenant(tenant.TenantId).GetAsync(route +
                "&minimum_boundary_revision=0", Xunit.TestContext.Current.CancellationToken);
            using var denied = await outsider.ForTenant(tenant.TenantId).GetAsync(route +
                $"&minimum_boundary_revision={approvedBoundaryRevision}", Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Conflict, future.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        }
        using var absentVersion = await owner.ForTenant(tenant.TenantId).GetAsync(
            $"/v1/boundary-versions/{Uuid.CreateVersion4()}?boundary_id={registration.BoundaryId}&minimum_boundary_revision={approvedBoundaryRevision}", Xunit.TestContext.Current.CancellationToken);
        using var absentBoundary = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/boundary-versions?boundary_id={Uuid.CreateVersion4()}" +
            $"&minimum_boundary_revision={approvedBoundaryRevision}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, absentVersion.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, absentBoundary.StatusCode);
        await using (var mcp = await McpScenario.ConnectAsync(owner,
                         new Uri(owner.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
        {
            var anchor = new Dictionary<string, object?>
            {
                ["tenant_id"] = tenant.TenantId,
                ["boundary_id"] = registration.BoundaryId,
                ["minimum_boundary_revision"] = approvedBoundaryRevision,
            };
            _ = await mcp.When("bdgrz.boundary.version.get",
                new Dictionary<string, object?>(anchor)
                {
                    ["version_id"] = registration.DraftVersionId,
                }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            _ = await mcp.When("bdgrz.boundary.versions.list", anchor, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
            _ = await mcp.When("bdgrz.boundary.version.effective.get",
                new Dictionary<string, object?>(anchor)
                {
                    ["effective_on"] = "2027-01-01",
                }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();
        }
        await using (var mcp = await McpScenario.ConnectAsync(outsider,
                         new Uri(outsider.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken))
            _ = await mcp.When("bdgrz.boundary.version.get",
                new Dictionary<string, object?>
                {
                    ["tenant_id"] = tenant.TenantId,
                    ["boundary_id"] = registration.BoundaryId,
                    ["version_id"] = registration.DraftVersionId,
                    ["minimum_boundary_revision"] = approvedBoundaryRevision,
                }, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
        using var beforeEffective = await owner.ForTenant(tenant.TenantId).GetAsync(
            $"/v1/boundaries/{registration.BoundaryId}/effective-version?effective_on=2026-12-31", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, beforeEffective.StatusCode);
        using var deniedEffective = await outsider.ForTenant(tenant.TenantId).GetAsync(
            $"/v1/boundaries/{registration.BoundaryId}/effective-version?effective_on=2027-01-01", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, deniedEffective.StatusCode);
        using var decisionsResponse = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/boundary-decisions?boundary_id={registration.BoundaryId}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, decisionsResponse.StatusCode);
        var decisions = await decisionsResponse.Content.ReadFromJsonAsync<BoundaryDecisionPageDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(["accept", "accept", "approve"], decisions?.Items.Select(item => item.Outcome));
        var projectedWaivedDecision = Assert.Single(decisions?.Items.Where(item =>
            item.SeparationOfDutiesWaived) ?? []);
        Assert.Equal(waiver.WaiverId, projectedWaivedDecision.SeparationOfDutiesWaiverId);
        Assert.Equal(decision.DecisionId, decisions?.Items[2].ReliesOnDecisionId);
        Assert.Equal(reviewedPreview.Digest, decisions?.Items[2].ImpactDigest);
        using var acceptedReview = await owner.ForTenant(tenant.TenantId).GetAsync(
            $"/v1/boundary-decisions/{decision.DecisionId}?boundary_id={registration.BoundaryId}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, acceptedReview.StatusCode);
        using var deniedDecisions = await outsider.ForTenant(tenant.TenantId).GetAsync($"/v1/boundary-decisions?boundary_id={registration.BoundaryId}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, deniedDecisions.StatusCode);

        using var secondTenantResponse = await owner.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
        {
            name = "Other boundary tenant",
            slug = $"other-boundary-{Guid.NewGuid():N}"[..24],
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, secondTenantResponse.StatusCode);
        var secondTenant = await secondTenantResponse.Content.ReadFromJsonAsync<TenantDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.NotNull(secondTenant);
        var secondTenantId = Uuid.Parse(secondTenant.TenantId, CultureInfo.InvariantCulture);
        var administratorsTeamId = BuiltInRbac.AdministratorsTeamId(secondTenantId);
        var secondTenantReady = false;
        string? lastReadinessResponse = null;
        deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(secondTenant.TenantId).GetAsync($"/v1/teams/{administratorsTeamId}", Xunit.TestContext.Current.CancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                secondTenantReady = true;
                break;
            }
            lastReadinessResponse = $"{(int)response.StatusCode} " +
                                    await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                lastReadinessResponse);
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.True(secondTenantReady,
            $"The second tenant's administration was not readable: {lastReadinessResponse}");
        using var crossTenantBoundary = await owner.ForTenant(secondTenant.TenantId).GetAsync($"/v1/boundaries/{registration.BoundaryId}", Xunit.TestContext.Current.CancellationToken);
        using var crossTenantList = await owner.ForTenant(secondTenant.TenantId).GetAsync($"/v1/boundaries?program_id={program.ProgramId}", Xunit.TestContext.Current.CancellationToken);
        using var crossTenantVersion = await owner.ForTenant(secondTenant.TenantId).GetAsync($"/v1/boundary-versions/{registration.DraftVersionId}?boundary_id={registration.BoundaryId}&minimum_boundary_revision={approvedBoundaryRevision}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, crossTenantBoundary.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, crossTenantList.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, crossTenantVersion.StatusCode);

        var systemOwnerId = await RecordPersonAsync(owner.ForTenant(tenant.TenantId), "/v1/people", "Payroll system owner");
        var accessOwnerId = await RecordPersonAsync(owner.ForTenant(tenant.TenantId), "/v1/people", "Payroll access owner");
        ApplicationRegistrationDocument? application = null;
        deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/applications/{Guid.NewGuid()}", new
            {
                name = "Payroll",
                purpose = "Run payroll for the boundary impact preview.",
                owner_reference = "Finance",
                classification = "internal",
                system_owner_person_id = systemOwnerId,
                access_owner_person_id = accessOwnerId,
                application_kind = "saas",
                criticality = "high",
            }, cancellationToken: TestContext.Current.CancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                application = await response.Content.ReadFromJsonAsync<ApplicationRegistrationDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                break;
            }
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.NotNull(application);
        var applicationProjected = false;
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/applications/{application.ApplicationId}", Xunit.TestContext.Current.CancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                applicationProjected = true;
                break;
            }
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.True(applicationProjected);
        var controlEntryId = Uuid.CreateVersion4();
        using var controlResponse = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync("/v1/controls/AC-BOUNDARY-IMPACT", new
        {
            program_id = program.ProgramId,
            content = new
            {
                title = "Review payroll access",
                objective = "Ensure payroll access is reviewed.",
                description = "The current Control draft applies to the governed payroll application.",
                implementation_narrative = "The compliance lead reviews the access listing.",
                expected_evidence_descriptions = new List<string> { "Access review record" },
                applicability = new[]
                {
                    new
                    {
                        entry_id = controlEntryId.ToString(),
                        subject_type = "application",
                        subject = "Payroll",
                        governed_record_id = (string?)application.ApplicationId,
                        rationale = "The draft applies to the declared payroll application.",
                        unresolved = false,
                    },
                },
            },
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, controlResponse.StatusCode);
        var control = await controlResponse.Content.ReadFromJsonAsync<ControlRegistrationDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.NotNull(control);
        var applicationScopeEntryId = Uuid.CreateVersion4();
        using var discardedSuccessorResponse = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/boundaries/{registration.BoundaryId}/successors/{Guid.NewGuid()}", new
        {
            expected_revision = approvedBoundaryRevision,
            expected_approved_version_id = registration.DraftVersionId,
            content,
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, discardedSuccessorResponse.StatusCode);
        var discardedSuccessor = await discardedSuccessorResponse.Content
            .ReadFromJsonAsync<BoundaryRegistrationDocument>(cancellationToken: TestContext.Current.CancellationToken);
        Assert.NotNull(discardedSuccessor);
        using var discarded = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/boundaries/{registration.BoundaryId}/drafts/{discardedSuccessor.DraftVersionId}/discards/{Guid.NewGuid()}", new
        {
            expected_revision = 1,
            rationale = "This draft was opened by mistake.",
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, discarded.StatusCode);

        using var successorResponse = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/boundaries/{registration.BoundaryId}/successors/{Guid.NewGuid()}", new
        {
            expected_revision = approvedBoundaryRevision + 2,
            expected_approved_version_id = registration.DraftVersionId,
            content = new
            {
                statement = "Service A, provider B, and payroll are in scope.",
                content.engagement_stage,
                content.trust_services_categories,
                entries = new[]
                {
                    new
                    {
                        entry_id = entryId.ToString(),
                        kind = "inclusion",
                        subject_type = "service",
                        subject = "Service A",
                        governed_record_id = (string?)null,
                        owner_reference = "Compliance lead",
                        rationale = "It processes customer data.",
                        unresolved = true,
                    },
                    new
                    {
                        entry_id = applicationScopeEntryId.ToString(),
                        kind = "inclusion",
                        subject_type = "application",
                        subject = "Payroll",
                        governed_record_id = (string?)application.ApplicationId,
                        owner_reference = "Finance",
                        rationale = "Payroll is in scope for the successor boundary.",
                        unresolved = false,
                    },
                },
            },
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, successorResponse.StatusCode);
        var successor = await successorResponse.Content
            .ReadFromJsonAsync<BoundaryRegistrationDocument>(cancellationToken: TestContext.Current.CancellationToken);
        Assert.NotNull(successor);
        BoundaryImpactPreviewDocument? successorPreview = null;
        deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenant.TenantId).GetAsync(
                $"/v1/boundary-versions/{successor.DraftVersionId}/impact?boundary_id={registration.BoundaryId}&expected_revision=1", Xunit.TestContext.Current.CancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                successorPreview = await response.Content
                    .ReadFromJsonAsync<BoundaryImpactPreviewDocument>(cancellationToken: TestContext.Current.CancellationToken);
                break;
            }
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.NotNull(successorPreview);
        Assert.False(successorPreview.Complete);
        Assert.Contains("controls", successorPreview.PendingContexts);
        Assert.Contains("evidence", successorPreview.PendingContexts);
        var controlsContribution = Assert.Single(successorPreview.Contributions,
            contribution => contribution.Context == "controls");
        Assert.False(controlsContribution.Complete);
        Assert.Contains(controlsContribution.Records, record =>
            record.RecordType == "control_draft" && record.RecordId == control.ControlId);
        Assert.Contains(successorPreview.Contributions.SelectMany(item => item.Records),
            record => record.RecordType == "program" && record.RecordId == program.ProgramId);
        using var successorReview = await reviewer.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/boundaries/{registration.BoundaryId}/drafts/{successor.DraftVersionId}/reviews/{Guid.NewGuid()}", new
        {
            expected_revision = 1,
            outcome = "accept",
            rationale = "The added provider is described.",
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, successorReview.StatusCode);
        BoundaryDecisionDocument? successorDecision = null;
        deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenant.TenantId).GetAsync($"/v1/boundaries/{registration.BoundaryId}", Xunit.TestContext.Current.CancellationToken);
            var view = await response.Content.ReadFromJsonAsync<BoundaryDocument>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            successorDecision = view?.LatestDecision;
            if (successorDecision?.Outcome == "accept" &&
                view?.Draft?.VersionId == successor.DraftVersionId)
                break;
            await Task.Delay(250, TestContext.Current.CancellationToken);
        }
        Assert.NotNull(successorDecision);
        using var reviewedDiscard = await owner.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/boundaries/{registration.BoundaryId}/drafts/{successor.DraftVersionId}/discards/{Guid.NewGuid()}", new
        {
            expected_revision = 1,
            rationale = "A reviewed version must remain in history.",
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, reviewedDiscard.StatusCode);
        using var incompleteApproval = await reviewer.ForTenant(tenant.TenantId).PutAsJsonAsync($"/v1/boundaries/{registration.BoundaryId}/drafts/{successor.DraftVersionId}/approvals/{Guid.NewGuid()}", new
        {
            expected_revision = 1,
            accepted_review_decision_id = successorDecision.DecisionId,
            effective_from = "2027-02-01",
            rationale = "Approval must wait for complete impact coverage.",
            impact_digest = successorPreview.Digest,
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, incompleteApproval.StatusCode);
    }

    [Fact]
    public async Task ShouldRecoverApprovedHistoryReadGivenCassieProjectionLag()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(
            [.. CassieProgramSchema.Statements, .. CassieBoundarySchema.Statements],
            ct: Xunit.TestContext.Current.CancellationToken);
        await using var factory = E2EAppFactory.Create(broker).WithWebHostBuilder(builder =>
            builder.UseSetting("Cassie:ConnectionString", database.ConnectionString));
        using var scope = factory.Services.CreateScope();
        var directory = Assert.IsType<CassieBoundaryDirectory>(scope.ServiceProvider
            .GetRequiredService<IBoundaryDirectoryReader>());
        var tenantId = Uuid.CreateVersion4();
        var boundaryId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var versionId = Uuid.CreateVersion5(boundaryId, "draft-1");
        var authorId = Uuid.CreateVersion4();
        var reviewerId = Uuid.CreateVersion4();
        var reviewId = Uuid.CreateVersion4();
        var approvalId = Uuid.CreateVersion4();
        var now = DateTimeOffset.UtcNow;
        var content = new BoundaryContent("System boundary", "readiness", ["security"], []);
        var source = new BoundaryRules(tenantId, boundaryId);
        Assert.True(source.Create(programId, versionId, content, authorId,
            "Author", now).IsSuccess);
        Assert.Null(source.Review(versionId, 1, reviewId, "accept", "Reviewed",
            reviewerId, "Reviewer", now.AddMinutes(1)));
        Assert.Null(source.Approve(versionId, 1, approvalId, reviewId,
            new DateOnly(2027, 1, 1), "Approved", "digest", reviewerId,
            "Reviewer", now.AddMinutes(2)));
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var boundarySources = scope.ServiceProvider.GetRequiredService<BoundaryReader>();
        await BoundarySeeds.AppendAsync(reader, scope.ServiceProvider.GetRequiredService<IAggregateWriter>(), scope.ServiceProvider.GetRequiredService<IImmutableContentStore>(), source, TestContext.Current.CancellationToken);
        var facts = new List<DomainEvent>();
        await foreach (var record in scope.ServiceProvider.GetRequiredService<IDomainEventReader>().ReadAsync(
            EventStreamPattern.ForPattern(tenantId.ToString(), SystemBoundary.Area, boundaryId.ToString()), EventCursor.Start, CancellationToken.None))
            if (!record.Event.Metadata.IsAudit)
                facts.Add(record.Event);
        var identity = new CheckpointIdentity("BoundaryDirectoryV3",
            EventStreamPattern.ForPattern(tenantId.ToString()));
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(facts[0], Xunit.TestContext.Current.CancellationToken);
            await directory.ApplyAsync(facts[1], Xunit.TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, Xunit.TestContext.Current.CancellationToken);
        }
        var handler = new GetBoundaryVersionHandler(directory,
            new BoundaryHistoryReadConsistency(directory, boundarySources));
        var request = new RequestContext<GetBoundaryVersion>(new GetBoundaryVersion(
            tenantId, boundaryId, versionId, 3), new ClaimsPrincipal());

        // Act
        var lagged = await handler.HandleAsync(request, CancellationToken.None);
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(facts[2], Xunit.TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, Xunit.TestContext.Current.CancellationToken);
        }
        var caughtUp = await handler.HandleAsync(request, CancellationToken.None);

        // Assert
        var lagError = Assert.IsType<RequestError>(lagged.Error);
        Assert.Equal(RequestErrorKind.Conflict, lagError.Kind);
        Assert.Contains("projection", lagError.Message, StringComparison.Ordinal);
        Assert.True(caughtUp.IsSuccess);
        Assert.Equal("approved", caughtUp.Value.Status);
        Assert.Equal(versionId, caughtUp.Value.VersionId);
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

    static async Task WaitForFounderAdministrationAsync(HttpClient owner, string tenantId,
        string ownerId)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        string? lastObservation = null;
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.ForTenant(tenantId).GetAsync($"/v1/members/{ownerId}/access");
            if (response.StatusCode == HttpStatusCode.OK)
            {
                using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                var permissions = document.RootElement.GetProperty("effective_permissions")
                    .EnumerateArray().Select(permission => permission.GetString()).ToArray();
                if (permissions.Contains(RbacPermissions.TenantRbacManage, StringComparer.Ordinal))
                    return;
                lastObservation = $"200 OK; effective permissions: {string.Join(", ", permissions)}";
            }
            else
                lastObservation = $"{(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}";
            await Task.Delay(250);
        }
        throw new TimeoutException($"Founder {ownerId} in tenant {tenantId} did not acquire " +
            $"{RbacPermissions.TenantRbacManage}; last access response: {lastObservation}");
    }

    static async Task<Guid> RecordPersonAsync(TenantHttpClient owner, string peoplePath,
        string displayName)
    {
        var personId = Guid.NewGuid();
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await owner.PutAsJsonAsync($"{peoplePath}/{personId}",
                new { display_name = displayName });
            if (response.StatusCode == HttpStatusCode.OK)
                return (await response.Content.ReadFromJsonAsync<PersonRegistrationDocument>())!
                    .PersonId;
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                await response.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }
        throw new InvalidOperationException("Person recording never became authorized.");
    }

    sealed class SourceReader(Aggregate source) : IAggregateReader
    {
        public ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate,
            CancellationToken ct = default) where TAggregate : Aggregate =>
            ValueTask.FromResult((TAggregate)source);
    }

    sealed record TenantDocument([property: JsonPropertyName("tenant_id")] string TenantId);
    sealed record PersonRegistrationDocument(
        [property: JsonPropertyName("person_id")] Guid PersonId);
    sealed record WaiverDocument(
        [property: JsonPropertyName("waiver_id")] string WaiverId,
        string Status,
        bool Active);
    sealed record ResponsibilitySetDocument(long Revision,
        IReadOnlyList<ResponsibilityAssignmentDocument> Assignments);
    sealed record ResponsibilityAssignmentDocument(
        [property: JsonPropertyName("assignment_id")] string AssignmentId,
        [property: JsonPropertyName("member_id")] string MemberId,
        string Type,
        [property: JsonPropertyName("separation_of_duties_waiver_ids")]
        IReadOnlyList<string> SeparationOfDutiesWaiverIds,
        [property: JsonPropertyName("revocation_reason")] string? RevocationReason);
    sealed record ResponsibilityConflictPreviewDocument(
        IReadOnlyList<ResponsibilityConflictDocument> Conflicts);
    sealed record ResponsibilityConflictDocument(string Kind);
    sealed record ProgramDocument([property: JsonPropertyName("program_id")] string ProgramId);
    sealed record BoundaryRegistrationDocument(
        [property: JsonPropertyName("boundary_id")] string BoundaryId,
        [property: JsonPropertyName("draft_version_id")] string DraftVersionId);
    sealed record ApplicationRegistrationDocument(
        [property: JsonPropertyName("application_id")] string ApplicationId);
    sealed record ControlRegistrationDocument(
        [property: JsonPropertyName("control_id")] string ControlId);
    sealed record BoundaryDocument(BoundaryVersionDocument? Draft,
        [property: JsonPropertyName("boundary_id")] string BoundaryId,
        [property: JsonPropertyName("latest_approved_version")] BoundaryVersionDocument? LatestApprovedVersion,
        [property: JsonPropertyName("latest_decision")] BoundaryDecisionDocument? LatestDecision,
        long Revision);
    sealed record BoundaryPageDocument(IReadOnlyList<BoundaryDocument> Items);
    sealed record BoundaryVersionDocument(
        [property: JsonPropertyName("version_id")] string VersionId,
        long Revision, BoundaryContentDocument Content, string Status,
        [property: JsonPropertyName("effective_from")] string? EffectiveFrom);
    sealed record BoundaryContentDocument(string Statement);
    sealed record BoundaryVersionPageDocument(IReadOnlyList<BoundaryVersionDocument> Items);
    sealed record BoundaryDecisionDocument(
        [property: JsonPropertyName("decision_id")] string DecisionId, string Outcome,
        [property: JsonPropertyName("relies_on_decision_id")] string? ReliesOnDecisionId,
        [property: JsonPropertyName("impact_digest")] string? ImpactDigest,
        [property: JsonPropertyName("separation_of_duties_waived")] bool SeparationOfDutiesWaived,
        [property: JsonPropertyName("separation_of_duties_waiver_id")] string? SeparationOfDutiesWaiverId);
    sealed record BoundaryDecisionPageDocument(IReadOnlyList<BoundaryDecisionDocument> Items);
    sealed record BoundaryImpactPreviewDocument(bool Complete, string Digest,
        IReadOnlyList<BoundaryChangeDocument> Changes,
        IReadOnlyList<BoundaryImpactContributionDocument> Contributions,
        [property: JsonPropertyName("pending_contexts")] IReadOnlyList<string> PendingContexts);
    sealed record BoundaryChangeDocument(string Field,
        [property: JsonPropertyName("change_type")] string ChangeType);
    sealed record BoundaryImpactContributionDocument(string Context, bool Complete,
        IReadOnlyList<BoundaryAffectedRecordDocument> Records);
    sealed record BoundaryAffectedRecordDocument(
        [property: JsonPropertyName("record_type")] string RecordType,
        [property: JsonPropertyName("record_id")] string RecordId);
}

// Boundary lifecycle tests exercise a fresh broker so tenant bootstrap cannot queue behind
// the unrelated tenant histories accumulated by the rest of the broker suite.
