using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Badger;
using Cntryl.Portia;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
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
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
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
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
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
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.E2E;

/// <summary>
///     Proves control activation with a non-signing-in person owner and template provenance,
///     reviewed criterion coverage and not-applicable decisions through the Fitz coverage
///     projections, control-linked risk treatment with residual assessment, the method-change
///     reassessment reactor, the full control impact preview, and proposal withdrawal against the
///     real broker on a standalone host and on split API and worker hosts.
/// </summary>
[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class ControlRiskGovernanceE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    static readonly string[] Scale = ["Rare", "Unlikely", "Possible", "Likely", "Almost certain"];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldGovernControlsRisksAndCoverageGivenBrokerHosts(bool splitHosts)
    {
        // Arrange
        var applicationName = $"compliance-governance-{Guid.NewGuid():N}";
        using var worker = splitHosts ? BuildWorker(applicationName) : null;
        if (worker is not null)
            await worker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        await using var baseFactory = E2EAppFactory.Create(broker, applicationName);
        await using var factory = baseFactory.WithWebHostBuilder(builder =>
            builder.UseSetting("Compliance:Controls:LifecycleEnabled", "true"));
        var priorHostMode = TestHostMode.Current;
        HttpClient ownerClient;
        HttpClient reviewerClient;
        HttpClient outsiderClient;
        try
        {
            TestHostMode.Set(splitHosts ? "api" : "in-process");
            ownerClient = factory.CreateClient();
            reviewerClient = factory.CreateClient();
            outsiderClient = factory.CreateClient();
        }
        finally
        {
            TestHostMode.Set(priorHostMode);
        }
        using var owner = ownerClient;
        using var reviewer = reviewerClient;
        using var outsider = outsiderClient;
        await TenantInvitationTestSupport.LoginAsync(owner,
            $"governance-owner-{Guid.NewGuid():N}@example.com");
        await TenantInvitationTestSupport.LoginAsync(outsider,
            $"governance-outsider-{Guid.NewGuid():N}@example.com");
        var (tenantId, programId) = await CreateProgramAsync(owner);
        var editions = await ReadAsync(await owner.ForTenant(tenantId).GetAsync("/v1/criteria-catalog-editions", Xunit.TestContext.Current.CancellationToken));
        var editionId = editions.EnumerateArray().First().GetProperty("edition_id").GetString()!;
        using (var selected = await RetryUntilAuthorizedAsync(() => owner.ForTenant(tenantId).PutAsJsonAsync(
                   $"/v1/criteria-edition/selections/{Uuid.CreateVersion4()}",
                   new { program_id = programId, expected_revision = 1, edition_id = editionId })))
            Assert.Equal(HttpStatusCode.OK, selected.StatusCode);
        await InviteReviewerAsync(factory, worker, owner, reviewer, tenantId);
        using var personResponse = await RetryUntilAuthorizedAsync(() => owner.ForTenant(tenantId).PutAsJsonAsync(
            $"/v1/people/{Guid.NewGuid()}", new { display_name = "Facilities manager" }));
        Assert.Equal(HttpStatusCode.OK, personResponse.StatusCode);
        var personId = (await ReadAsync(personResponse)).GetProperty("person_id").GetString()!;

        // Act: activate a template control owned by a person who does not sign in.
        using var controlResponse = await owner.ForTenant(tenantId).PutAsJsonAsync("/v1/controls/AC-GOV", new
        {
            program_id = programId,
            content = Content("Badge access review", new
            {
                origin = "template",
                source_name = "Starter pack",
                source_reference = "AC-1",
            }),
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, controlResponse.StatusCode);
        var controlId = (await ReadAsync(controlResponse)).GetProperty("control_id").GetString()!;
        using (var designated = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/draft-owner-person", new
        {
            command_id = Guid.NewGuid(),
            program_id = programId,
            expected_revision = 1,
            person_id = personId,
            rationale = "The facilities manager owns badge access.",
        }, cancellationToken: TestContext.Current.CancellationToken))
            Assert.Equal(HttpStatusCode.OK, designated.StatusCode);
        using (var selfReview = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/draft/reviews/{Guid.NewGuid()}", new { program_id = programId, expected_revision = 1, outcome = "accept", rationale = "Mine." }, cancellationToken: TestContext.Current.CancellationToken))
            Assert.Equal(HttpStatusCode.Forbidden, selfReview.StatusCode);
        using (var reviewed = await RetryUntilAuthorizedAsync(() => reviewer.ForTenant(tenantId).PutAsJsonAsync(
                   $"/v1/controls/{controlId}/draft/reviews/{Guid.NewGuid()}",
                   new { program_id = programId, expected_revision = 1, outcome = "accept", rationale = "Complete." })))
            Assert.Equal(HttpStatusCode.OK, reviewed.StatusCode);
        var reviewId = (await ReadAsync(await owner.ForTenant(tenantId).GetAsync($"/v1/control-decisions?program_id={programId}&control_id={controlId}", Xunit.TestContext.Current.CancellationToken)))
            .GetProperty("items")[0].GetProperty("decision_id").GetString()!;
        using (var approved = await reviewer.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/draft/approvals/{Guid.NewGuid()}", new
        {
            program_id = programId,
            expected_revision = 1,
            accepted_review_decision_id = reviewId,
            effective_from = "2026-10-01",
            rationale = "Ready to operate.",
        }, cancellationToken: TestContext.Current.CancellationToken))
            Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        var version = await ReadAsync(await owner.ForTenant(tenantId).GetAsync($"/v1/controls/{controlId}/current-version?program_id={programId}", Xunit.TestContext.Current.CancellationToken));
        var versionId = version.GetProperty("version_id").GetString()!;

        // Act: map one criterion and record another as not applicable, each reviewed.
        using var mappingResponse = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/control-mappings/{Guid.NewGuid()}", new
        {
            program_id = programId,
            control_id = controlId,
            control_version_id = versionId,
            edition_id = editionId,
            criterion_identifier = "CC6.1",
            expected_revision = 0,
            rationale = "Badge reviews restrict physical access.",
            applicability_explanation = "Applies to every office.",
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, mappingResponse.StatusCode);
        var mappingId = (await ReadAsync(mappingResponse)).GetProperty("mapping_id").GetString()!;
        using (var mappingReview = await reviewer.ForTenant(tenantId).PutAsJsonAsync($"/v1/control-mappings/{mappingId}/reviews/{Guid.NewGuid()}", new { program_id = programId, expected_revision = 1, outcome = "accept", rationale = "Supported." }, cancellationToken: TestContext.Current.CancellationToken))
            Assert.Equal(HttpStatusCode.OK, mappingReview.StatusCode);
        using var notApplicable = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/criterion-applicability/{Guid.NewGuid()}", new
        {
            program_id = programId,
            edition_id = editionId,
            criterion_identifier = "CC1.1",
            expected_revision = 0,
            rationale = "The criterion is carved out of this engagement.",
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, notApplicable.StatusCode);
        var decisionId = (await ReadAsync(notApplicable)).GetProperty("decision_id").GetString()!;
        using (var selfDecision = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/criterion-applicability/{decisionId}/reviews/{Guid.NewGuid()}", new { program_id = programId, expected_revision = 1, outcome = "accept", rationale = "Mine." }, cancellationToken: TestContext.Current.CancellationToken))
            Assert.Equal(HttpStatusCode.Forbidden, selfDecision.StatusCode);
        using (var decisionReview = await reviewer.ForTenant(tenantId).PutAsJsonAsync($"/v1/criterion-applicability/{decisionId}/reviews/{Guid.NewGuid()}", new { program_id = programId, expected_revision = 1, outcome = "accept", rationale = "Agreed." }, cancellationToken: TestContext.Current.CancellationToken))
            Assert.Equal(HttpStatusCode.OK, decisionReview.StatusCode);
        var coverage = await WaitForCoverageAsync(owner.ForTenant(tenantId),
            $"/v1/criteria-coverage?program_id={programId}&kind=criterion&limit=200");
        var decisions = await WaitForOkAsync(owner.ForTenant(tenantId), $"/v1/criterion-applicability?program_id={programId}");

        // Act: treat a risk with the control and record its residual assessment.
        using var riskResponse = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/risks/{RiskDraftHttpRequests.RiskIdFor($"{tenantId}", $"{programId}", "R-GOV")}", new
        {
            program_id = programId,
            identifier = "R-GOV",
            title = "Unauthorized office entry",
            scenario = "A former employee keeps a working badge",
            potential_effect = "Physical access to equipment",
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, riskResponse.StatusCode);
        var riskId = (await ReadAsync(riskResponse)).GetProperty("risk_id").GetString()!;
        await PublishMethodAsync(owner.ForTenant(tenantId), programId, 0);
        using (var inherent = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/risks/{riskId}/assessments/{Guid.NewGuid()}", Assessment(
                   programId, 0, "inherent", 4), Xunit.TestContext.Current.CancellationToken))
            Assert.Equal(HttpStatusCode.OK, inherent.StatusCode);
        using (var treatment = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/risks/{riskId}/treatment", new
        {
            command_id = Guid.NewGuid(),
            program_id = programId,
            expected_revision = 1,
            kind = "mitigate",
            rationale = "Quarterly badge reviews.",
        }, cancellationToken: TestContext.Current.CancellationToken))
            Assert.Equal(HttpStatusCode.OK, treatment.StatusCode);
        using var earlyResidual = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/risks/{riskId}/assessments/{Guid.NewGuid()}",
            Assessment(programId, 2, "residual", 2), Xunit.TestContext.Current.CancellationToken);
        using var treatmentResponse = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/risks/{riskId}/control-treatments/{Guid.NewGuid()}", new
        {
            program_id = programId,
            expected_revision = 0,
            control_id = controlId,
            control_version_id = versionId,
            rationale = "The badge review removes stale access.",
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, treatmentResponse.StatusCode);
        var treatmentId = (await ReadAsync(treatmentResponse)).GetProperty("treatment_id")
            .GetString()!;
        using var selfTreatmentReview = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/risks/{riskId}/control-treatments/{treatmentId}/reviews/{Guid.NewGuid()}", new { program_id = programId, expected_revision = 1, outcome = "accept", rationale = "Mine." }, cancellationToken: TestContext.Current.CancellationToken);
        using (var treatmentReview = await reviewer.ForTenant(tenantId).PutAsJsonAsync($"/v1/risks/{riskId}/control-treatments/{treatmentId}/reviews/{Guid.NewGuid()}", new { program_id = programId, expected_revision = 1, outcome = "accept", rationale = "Supported." }, cancellationToken: TestContext.Current.CancellationToken))
            Assert.Equal(HttpStatusCode.OK, treatmentReview.StatusCode);
        using var residual = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/risks/{riskId}/assessments/{Guid.NewGuid()}",
            Assessment(programId, 2, "residual", 2), Xunit.TestContext.Current.CancellationToken);

        // Act: a later method version raises a durable reassessment trigger through the reactor.
        await PublishMethodAsync(owner.ForTenant(tenantId), programId, 1);
        var governance = await WaitForTriggerAsync(owner.ForTenant(tenantId), $"/v1/risks/{riskId}/governance?program_id={programId}");
        var evaluation = await WaitForOkAsync(owner.ForTenant(tenantId), $"/v1/risks/{riskId}/evaluation?program_id={programId}");

        // Act: propose a successor, preview its full impact, then withdraw it.
        using var successorResponse = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/successors/{Guid.NewGuid()}", new
        {
            program_id = programId,
            expected_approved_version_id = versionId,
            content = Content("Badge access review v2", null),
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, successorResponse.StatusCode);
        var successorRevision = (await ReadAsync(successorResponse)).GetProperty("revision")
            .GetInt64();
        var preview = await ReadAsync(await owner.ForTenant(tenantId).GetAsync(
            $"/v1/controls/{controlId}/impact?program_id={programId}&expected_revision={successorRevision}", Xunit.TestContext.Current.CancellationToken));
        using var withdrawn = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/proposal-withdrawals/{Guid.NewGuid()}", new { program_id = programId, expected_revision = successorRevision, rationale = "Deferred to next year." }, cancellationToken: TestContext.Current.CancellationToken);
        var restored = await WaitForDraftRevisionAsync(owner.ForTenant(tenantId), $"/v1/controls/{controlId}/draft?program_id={programId}",
            successorRevision + 1);
        var controlDecisions = await ReadAsync(await owner.ForTenant(tenantId).GetAsync($"/v1/control-decisions?program_id={programId}&control_id={controlId}", Xunit.TestContext.Current.CancellationToken));
        using var outsiderGovernance = await outsider.ForTenant(tenantId).GetAsync($"/v1/risks/{riskId}/governance?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
        using var outsiderCoverage = await outsider.ForTenant(tenantId).GetAsync($"/v1/criteria-coverage?program_id={programId}", Xunit.TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("verified_person", version.GetProperty("owner_resolution").GetString());
        Assert.Equal(personId, version.GetProperty("owner_person_id").GetString());
        Assert.Equal("template", version.GetProperty("content_origin").GetString());
        Assert.Equal("Starter pack", version.GetProperty("content").GetProperty("provenance")
            .GetProperty("source_name").GetString());
        var items = coverage.GetProperty("items").EnumerateArray().ToArray();
        var mapped = items.Single(item => item.GetProperty("identifier").GetString() == "CC6.1");
        Assert.Equal("mapped", mapped.GetProperty("coverage_state").GetString());
        Assert.False(mapped.GetProperty("mapped_controls")[0].GetProperty("remap_required")
            .GetBoolean());
        var excluded = items.Single(item => item.GetProperty("identifier").GetString() == "CC1.1");
        Assert.Equal("not_applicable", excluded.GetProperty("coverage_state").GetString());
        Assert.Equal(decisionId, excluded.GetProperty("not_applicable_decision_id").GetString());
        Assert.Equal("not_applicable", decisions.GetProperty("items")[0].GetProperty("status")
            .GetString());
        Assert.Equal(HttpStatusCode.Conflict, earlyResidual.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, selfTreatmentReview.StatusCode);
        Assert.Equal(HttpStatusCode.OK, residual.StatusCode);
        Assert.Equal(4, (await ReadAsync(residual)).GetProperty("score").GetInt32());
        Assert.Equal("accepted", governance.GetProperty("control_treatments")[0]
            .GetProperty("status").GetString());
        var trigger = governance.GetProperty("reassessment_triggers")[0];
        Assert.Equal("method_changed", trigger.GetProperty("trigger_kind").GetString());
        Assert.Equal("open", trigger.GetProperty("status").GetString());
        Assert.Equal("reassessment_due", evaluation.GetProperty("status").GetString());
        var contributions = preview.GetProperty("contributions").EnumerateArray()
            .ToDictionary(item => item.GetProperty("context").GetString()!);
        Assert.Equal(mappingId, contributions["mappings"].GetProperty("records")[0]
            .GetProperty("record_id").GetString());
        Assert.Equal(treatmentId, contributions["risk_treatments"].GetProperty("records")[0]
            .GetProperty("record_id").GetString());
        Assert.Equal("complete", contributions["readiness"].GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.OK, withdrawn.StatusCode);
        Assert.Equal("Badge access review", restored.GetProperty("content").GetProperty("title")
            .GetString());
        Assert.Equal(versionId, restored.GetProperty("draft_version_id").GetString());
        Assert.Equal("withdrawal", controlDecisions.GetProperty("items").EnumerateArray().Last()
            .GetProperty("kind").GetString());
        Assert.Equal(HttpStatusCode.NotFound, outsiderGovernance.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, outsiderCoverage.StatusCode);
    }

    static object Content(string title, object? provenance) => new
    {
        title,
        objective = "Restrict office access to current staff",
        description = "Management reviews badge access",
        implementation_narrative = "The office manager reviews active badges quarterly.",
        expected_evidence_descriptions = new[] { "Dated badge review record" },
        provenance,
    };

    static object Assessment(Guid programId, long expectedRevision, string phase, int rating) => new
    {
        program_id = programId,
        expected_revision = expectedRevision,
        method_version = 1,
        phase,
        likelihood = rating,
        impact = rating,
        rationale = "Assessed against the qualitative scale.",
    };

    static async Task PublishMethodAsync(TenantHttpClient owner, Guid programId,
        long expectedVersion)
    {
        using var published = await owner.PostAsJsonAsync("/v1/risk-method/versions",
            new
            {
                program_id = programId,
                expected_version = expectedVersion,
                likelihood_scale = Scale,
                impact_scale = Scale,
                appetite_threshold = 12,
            });
        Assert.Equal(HttpStatusCode.Created, published.StatusCode);
    }

    static async Task InviteReviewerAsync(WebApplicationFactory<Program> factory, IHost? worker,
        HttpClient owner, HttpClient reviewer, Guid tenantId)
    {
        var reviewerEmail = $"governance-reviewer-{Guid.NewGuid():N}@example.com";
        var invitationId = Uuid.CreateVersion4();
        using var invitation = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/invitations/{invitationId}",
            new { email_address = reviewerEmail, affiliation = "client_personnel", administrator = false });
        Assert.Equal(HttpStatusCode.OK, invitation.StatusCode);
        var delivery = worker is not null
            ? worker.Services.GetRequiredService<MockTenantInvitationDelivery>()
            : factory.Services.GetRequiredService<MockTenantInvitationDelivery>();
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        string? token = null;
        while (DateTimeOffset.UtcNow < deadline &&
               !delivery.TryGetLatest(Uuid.Parse(tenantId.ToString(), CultureInfo.InvariantCulture),
                   reviewerEmail, out token))
            await Task.Delay(250);
        Assert.NotNull(token);
        var reviewerId = await TenantInvitationTestSupport.LoginAsync(reviewer, reviewerEmail);
        await TenantInvitationTestSupport.VerifyEmailAsync(factory, reviewer, reviewerId,
            reviewerEmail, worker?.Services.GetRequiredService<MockEmailChallengeDelivery>());
        using var accepted = await reviewer.ForTenant(tenantId).PutAsJsonAsync($"/v1/invitations/{invitationId}/acceptance",
            new { email_address = reviewerEmail, token });
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        var tenant = Uuid.Parse(tenantId.ToString(), CultureInfo.InvariantCulture);
        var reviewerMemberId = RbacIds.Member(tenant,
            Uuid.Parse(reviewerId, CultureInfo.InvariantCulture));
        using var assigned = await RetryUntilAuthorizedAsync(() => MembershipRequests.AssignTeamMemberAsync(
            worker?.Services ?? factory.Services, owner, tenant, BuiltInRbac.PowerUsersTeamId(tenant),
            reviewerMemberId));
        Assert.Equal(HttpStatusCode.OK, assigned.StatusCode);
        await TeamAuthorityE2ESupport.WaitForPowerUsersTeamRoleAsync(owner, tenant);
    }

    static async Task<HttpResponseMessage> RetryUntilAuthorizedAsync(
        Func<Task<HttpResponseMessage>> send)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (true)
        {
            var response = await send();
            if (response.StatusCode is not (HttpStatusCode.NotFound or HttpStatusCode.Forbidden) ||
                DateTimeOffset.UtcNow >= deadline)
                return response;
            response.Dispose();
            await Task.Delay(250);
        }
    }

    static async Task<JsonElement> WaitForCoverageAsync(TenantHttpClient client, string path)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync(path);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                var page = await ReadAsync(response);
                var states = page.GetProperty("items").EnumerateArray().ToDictionary(
                    item => item.GetProperty("identifier").GetString()!,
                    item => item.GetProperty("coverage_state").GetString());
                if (states.GetValueOrDefault("CC6.1") == "mapped" &&
                    states.GetValueOrDefault("CC1.1") == "not_applicable")
                    return page;
            }
            else
            {
                Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
                Assert.Equal("true", response.Headers.GetValues("Portia-Transient").Single());
            }
            await Task.Delay(250);
        }
        throw new TimeoutException("The coverage projections did not catch up.");
    }

    static async Task<JsonElement> WaitForTriggerAsync(TenantHttpClient client, string path)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var governance = await ReadAsync(response);
            if (governance.GetProperty("reassessment_triggers").GetArrayLength() > 0)
                return governance;
            await Task.Delay(250);
        }
        throw new TimeoutException("The method reassessment reactor did not raise a trigger.");
    }

    static async Task<JsonElement> WaitForOkAsync(TenantHttpClient client, string path)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync(path);
            if (response.StatusCode == HttpStatusCode.OK)
                return await ReadAsync(response);
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            await Task.Delay(250);
        }
        throw new TimeoutException($"The projection behind {path} did not catch up.");
    }

    static async Task<JsonElement> WaitForDraftRevisionAsync(TenantHttpClient client, string path,
        long revision)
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

    static async Task<(Guid TenantId, Guid ProgramId)> CreateProgramAsync(HttpClient owner)
    {
        using var tenant = await owner.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
        {
            name = "Governance tenant",
            slug = $"governance-{Guid.NewGuid():N}"[..24],
        });
        Assert.Equal(HttpStatusCode.Created, tenant.StatusCode);
        var tenantId = Guid.Parse((await ReadAsync(tenant)).GetProperty("tenant_id").GetString()!);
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
                return (tenantId, Guid.Parse((await ReadAsync(program))
                    .GetProperty("program_id").GetString()!));
            Assert.True(program.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                await program.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }
        throw new TimeoutException("Program creation never became authorized after tenant bootstrap.");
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
