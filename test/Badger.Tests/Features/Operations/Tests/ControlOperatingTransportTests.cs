using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Badger.Tests.E2E;
using Badger.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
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
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Contracts;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Controls.Aggregates;
using Badger.Features.Controls.Models;
using Badger.Features.Exports.Commands;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Commands;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Readers;
using Badger.Features.Work.Commands;
using Badger.Tests;
namespace Badger.Tests.Features.Operations.Tests;

[Trait("Category", "WebIntegration")]
public sealed class ControlOperatingTransportTests
{
    const string Base = "/v1/controls/{control_id}";

    [Fact]
    public async Task ShouldDescribePlanAndOccurrenceRoutesAsIdentifiedPutOperationsGivenOpenApi()
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        var routes = new[]
        {
            "/v1/control-operating-plan-versions/{plan_version_id}",
            Base + "/operating-plan/proposals/{plan_version_id}/approvals/{command_id}",
            Base + "/occurrences/{command_id}",
            Base + "/occurrences/{occurrence_id}/attestations/{command_id}",
            Base + "/occurrences/{occurrence_id}/corrections/{command_id}",
            Base + "/occurrences/{occurrence_id}/reviews/{command_id}",
        };

        // Act
        using var response = await client.GetAsync("/openapi/v1.json", cancellationToken: TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStreamAsync(cancellationToken: TestContext.Current.CancellationToken));

        // Assert
        Assert.True(response.IsSuccessStatusCode);
        var paths = document.RootElement.GetProperty("paths");
        foreach (var route in routes)
        {
            var operation = paths.GetProperty(route).GetProperty("put");
            Assert.True(operation.TryGetProperty("requestBody", out _), route);
            Assert.True(operation.GetProperty("responses").TryGetProperty("200", out _), route);
            Assert.False(operation.GetProperty("responses").TryGetProperty("202", out _), route);
        }

        foreach (var retired in new[]
                 {
                     Base + "/occurrences", Base + "/operating-plan/proposals", "/v1/control-occurrences",
                     "/v1/control-operating-plan-versions",
                 })
            Assert.False(paths.TryGetProperty(retired, out var item) && item.TryGetProperty("post", out _), retired);
    }

    [Fact]
    public async Task ShouldReplayExactBodyAndConflictChangedIntentGivenPlanRoutes()
    {
        // Arrange
        await using var factory = Factory();
        using var owner = factory.CreateClient();
        using var approver = factory.CreateClient();
        var fixture = await ArrangeAsync(factory, owner, approver);
        var plan = Guid.NewGuid();
        var proposalPath = $"/v1/control-operating-plan-versions/{plan}";

        // Act
        using var proposed = await owner.ForTenant(fixture.TenantId).PutAsync(proposalPath, Json(fixture.Proposal(0, "Owner runs it monthly.")), cancellationToken: TestContext.Current.CancellationToken);
        var proposedText = await proposed.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var proposedAgain = await owner.ForTenant(fixture.TenantId).PutAsync(proposalPath, Json(fixture.Proposal(0, "Owner runs it monthly.")), cancellationToken: TestContext.Current.CancellationToken);
        using var changedProposal = await owner.ForTenant(fixture.TenantId).PutAsync(proposalPath, Json(fixture.Proposal(0, "A changed rationale.")), cancellationToken: TestContext.Current.CancellationToken);
        var approvalPath = $"{fixture.ControlPath}/operating-plan/proposals/{plan}/approvals/{Guid.NewGuid()}";
        using var approved = await approver.ForTenant(fixture.TenantId).PutAsync(approvalPath,
            Json($$"""{"program_id":"{{fixture.ProgramId}}","expected_revision":1,"rationale":"Independent approval."}"""), cancellationToken: TestContext.Current.CancellationToken);
        var approvedText = await approved.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var approvedAgain = await approver.ForTenant(fixture.TenantId).PutAsync(approvalPath,
            Json($$"""{"program_id":"{{fixture.ProgramId}}","expected_revision":1,"rationale":"Independent approval."}"""), cancellationToken: TestContext.Current.CancellationToken);
        using var changedApproval = await approver.ForTenant(fixture.TenantId).PutAsync(approvalPath,
            Json($$"""{"program_id":"{{fixture.ProgramId}}","expected_revision":1,"rationale":"A changed rationale."}"""), cancellationToken: TestContext.Current.CancellationToken);
        using var proposedAfterApproval = await owner.ForTenant(fixture.TenantId).PutAsync(proposalPath, Json(fixture.Proposal(0, "Owner runs it monthly.")), cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, proposed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, proposedAgain.StatusCode);
        Assert.Equal(proposedText, await proposedAgain.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.Conflict, changedProposal.StatusCode);
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        Assert.Equal(HttpStatusCode.OK, approvedAgain.StatusCode);
        Assert.Equal(approvedText, await approvedAgain.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.Conflict, changedApproval.StatusCode);
        Assert.Equal(proposedText, await proposedAfterApproval.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        using var document = JsonDocument.Parse(approvedText);
        Assert.Equal("approved", document.RootElement.GetProperty("status").GetString());
        Assert.Equal(plan.ToString(), document.RootElement.GetProperty("plan_version_id").GetString());
        await AssertFrozenResponseAsync(factory, fixture, nameof(ProposeControlOperatingPlan), proposed);
        await AssertFrozenResponseAsync(factory, fixture, nameof(ApproveControlOperatingPlan), approved);
    }

    [Fact]
    public async Task ShouldReplayExactBodyAndConflictChangedIntentGivenOccurrenceRoutes()
    {
        // Arrange
        await using var factory = Factory();
        using var owner = factory.CreateClient();
        using var reviewer = factory.CreateClient();
        var fixture = await ArrangeAsync(factory, owner, reviewer);
        var plan = Guid.NewGuid();
        using var proposed = await owner.ForTenant(fixture.TenantId).PutAsync($"/v1/control-operating-plan-versions/{plan}",
            Json(fixture.Proposal(0, "Owner runs it monthly.")), cancellationToken: TestContext.Current.CancellationToken);
        using var approved = await reviewer.ForTenant(fixture.TenantId).PutAsync(
            $"{fixture.ControlPath}/operating-plan/proposals/{plan}/approvals/{Guid.NewGuid()}",
            Json($$"""{"program_id":"{{fixture.ProgramId}}","expected_revision":1,"rationale":"Independent approval."}"""), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        using var missed = await owner.ForTenant(fixture.TenantId).GetAsync($"{fixture.OccurrencesPath}&state=missed", cancellationToken: TestContext.Current.CancellationToken);
        var occurrence = JsonElement.Parse(await missed.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))
            .GetProperty("items")[0].GetProperty("occurrence_id").GetString()!;
        var occurrencePath = $"{fixture.ControlPath}/occurrences/{occurrence}";
        var attestPath = $"{occurrencePath}/attestations/{Guid.NewGuid()}";
        var attestation = $$"""{"program_id":"{{fixture.ProgramId}}","expected_revision":0,"result":"failed","performed_at":"2026-01-01T00:00:00Z","notes":"Started.","rationale":"The export tool was unavailable.","evidence":[]}""";

        // Act
        using var attested = await owner.ForTenant(fixture.TenantId).PutAsync(attestPath, Json(attestation), cancellationToken: TestContext.Current.CancellationToken);
        var attestedText = await attested.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var attestedAgain = await owner.ForTenant(fixture.TenantId).PutAsync(attestPath, Json(attestation), cancellationToken: TestContext.Current.CancellationToken);
        using var changedAttestation = await owner.ForTenant(fixture.TenantId).PutAsync(attestPath,
            Json(attestation.Replace("Started.", "Restarted.", StringComparison.Ordinal)), cancellationToken: TestContext.Current.CancellationToken);
        var attestationId = JsonElement.Parse(attestedText).GetProperty("attestations")[0]
            .GetProperty("attestation_id").GetString();
        var reviewPath = $"{occurrencePath}/reviews/{Guid.NewGuid()}";
        var review = $$"""{"program_id":"{{fixture.ProgramId}}","expected_revision":2,"attestation_id":"{{attestationId}}","outcome":"returned","rationale":"Add support."}""";
        using var reviewed = await reviewer.ForTenant(fixture.TenantId).PutAsync(reviewPath, Json(review), cancellationToken: TestContext.Current.CancellationToken);
        var reviewedText = await reviewed.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var reviewedAgain = await reviewer.ForTenant(fixture.TenantId).PutAsync(reviewPath, Json(review), cancellationToken: TestContext.Current.CancellationToken);
        using var changedReview = await reviewer.ForTenant(fixture.TenantId).PutAsync(reviewPath,
            Json(review.Replace("Add support.", "Other.", StringComparison.Ordinal)), cancellationToken: TestContext.Current.CancellationToken);
        var correctPath = $"{occurrencePath}/corrections/{Guid.NewGuid()}";
        var correction = $$"""{"program_id":"{{fixture.ProgramId}}","expected_revision":3,"result":"complete","performed_at":"2026-01-01T00:00:00Z","notes":"Done.","evidence":[{"expected_evidence_index":0,"kind":"external","reference":"https://tickets.example/REV-1","description":"Signed review"}],"correction_reason":"Support attached."}""";
        using var corrected = await owner.ForTenant(fixture.TenantId).PutAsync(correctPath, Json(correction), cancellationToken: TestContext.Current.CancellationToken);
        var correctedText = await corrected.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var correctedAgain = await owner.ForTenant(fixture.TenantId).PutAsync(correctPath, Json(correction), cancellationToken: TestContext.Current.CancellationToken);
        using var changedCorrection = await owner.ForTenant(fixture.TenantId).PutAsync(correctPath,
            Json(correction.Replace("Support attached.", "Other.", StringComparison.Ordinal)), cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, attested.StatusCode);
        Assert.Equal(attestedText, await attestedAgain.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.Conflict, changedAttestation.StatusCode);
        Assert.Equal(HttpStatusCode.OK, reviewed.StatusCode);
        Assert.Equal(reviewedText, await reviewedAgain.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.Conflict, changedReview.StatusCode);
        Assert.Equal(HttpStatusCode.OK, corrected.StatusCode);
        Assert.Equal(correctedText, await correctedAgain.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.Conflict, changedCorrection.StatusCode);
        Assert.Equal("submitted", JsonElement.Parse(correctedText).GetProperty("state").GetString());
        Assert.Equal("returned", JsonElement.Parse(reviewedText).GetProperty("state").GetString());
        var occurrenceId = Uuid.Parse(occurrence, CultureInfo.InvariantCulture);
        await AssertFrozenResponseAsync(factory, fixture, nameof(AttestControlOccurrence), attested, occurrenceId);
        await AssertFrozenResponseAsync(factory, fixture, nameof(ReviewControlOccurrence), reviewed, occurrenceId);
        await AssertFrozenResponseAsync(factory, fixture, nameof(CorrectControlAttestation), corrected, occurrenceId);
    }

    [Fact]
    public async Task ShouldOpenOneOccurrencePerBusinessWindowGivenOpenRoute()
    {
        // Arrange
        await using var factory = Factory();
        using var owner = factory.CreateClient();
        using var approver = factory.CreateClient();
        var fixture = await ArrangeAsync(factory, owner, approver);
        var plan = Guid.NewGuid();
        using var proposed = await owner.ForTenant(fixture.TenantId).PutAsync($"/v1/control-operating-plan-versions/{plan}",
            Json(fixture.Proposal(0, "Owner opens work when triggered.", adHoc: true)), cancellationToken: TestContext.Current.CancellationToken);
        using var approved = await approver.ForTenant(fixture.TenantId).PutAsync(
            $"{fixture.ControlPath}/operating-plan/proposals/{plan}/approvals/{Guid.NewGuid()}",
            Json($$"""{"program_id":"{{fixture.ProgramId}}","expected_revision":1,"rationale":"Independent approval."}"""), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var open = JsonSerializer.Serialize(new
        {
            program_id = fixture.ProgramId.ToString(),
            trigger = "Release 4.2",
            occurred_on = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            expected_revision = 0,
            business_window = new { kind = "event", source_kind = "release", source_id = "4.2" },
        });
        var path = $"{fixture.ControlPath}/occurrences/{Guid.NewGuid()}";

        // Act
        using var first = await owner.ForTenant(fixture.TenantId).PutAsync(path, Json(open), cancellationToken: TestContext.Current.CancellationToken);
        var firstText = await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var retried = await owner.ForTenant(fixture.TenantId).PutAsync(path, Json(open), cancellationToken: TestContext.Current.CancellationToken);
        using var secondCommand = await owner.ForTenant(fixture.TenantId).PutAsync($"{fixture.ControlPath}/occurrences/{Guid.NewGuid()}", Json(open), cancellationToken: TestContext.Current.CancellationToken);
        using var list = await owner.ForTenant(fixture.TenantId).GetAsync(fixture.OccurrencesPath, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(firstText, await retried.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.Conflict, secondCommand.StatusCode);
        var items = JsonElement.Parse(await list.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).GetProperty("items");
        Assert.Equal(1, items.GetArrayLength());
        Assert.Equal(JsonElement.Parse(firstText).GetProperty("occurrence_id").GetString(),
            items[0].GetProperty("occurrence_id").GetString());
    }

    [Fact]
    public async Task ShouldRequireCurrentGrantBeforeFrozenReplayGivenProductionOperatingPlanRoute()
    {
        // Arrange
        var permissions = new MutablePermissions();
        await using var factory = Factory(permissions);
        using var owner = factory.CreateClient();
        using var approver = factory.CreateClient();
        var fixture = await ArrangeAsync(factory, owner, approver);
        var route = $"/v1/control-operating-plan-versions/{Uuid.CreateVersion4()}";
        var json = fixture.Proposal(0, "Original scoped proposal.");
        using var first = await owner.ForTenant(fixture.TenantId).PutAsync(route, Json(json), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        await AssertFrozenResponseAsync(factory, fixture, nameof(ProposeControlOperatingPlan), first);
        permissions.Allowed = false;

        // Act
        using var denied = await owner.ForTenant(fixture.TenantId).PutAsync(route, Json(json), cancellationToken: TestContext.Current.CancellationToken);
        using var anonymous = factory.CreateClient();
        using var unauthorized = await anonymous.ForTenant(fixture.TenantId).PutAsync(route, Json(json), cancellationToken: TestContext.Current.CancellationToken);
        await using var scope = factory.Services.CreateAsyncScope();
        var retained = await scope.ServiceProvider.GetRequiredService<IAggregateReader>().HydrateAsync(
            new ControlOperatingPlan(fixture.TenantId, fixture.ProgramId, fixture.ControlId), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        Assert.Equal(1, retained.Revision);
    }

    static async Task AssertFrozenResponseAsync(WebApplicationFactory<Program> factory, Arranged fixture,
        string commandKind, HttpResponseMessage response, Uuid? occurrenceId = null)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var stream = occurrenceId is { } id
            ? new ControlOccurrence(fixture.TenantId, fixture.ProgramId, fixture.ControlId, id).Stream
            : new ControlOperatingPlan(fixture.TenantId, fixture.ProgramId, fixture.ControlId).Stream;
        var matches = new List<INativeOperationFact>();
        await foreach (var record in services.GetRequiredService<IDomainEventReader>().ReadAsync(stream, 0, CancellationToken.None))
            if (!record.Event.Metadata.IsAudit && record.Event is INativeOperationFact native && native.Operation.CommandKind == commandKind)
                matches.Add(native);
        var fact = Assert.Single(matches);
        var content = services.GetRequiredService<IImmutableContentStore>();
        var descriptor = await FirstResponses.ReplayAsync(content, fixture.TenantId.ToString(), fact.FirstResponse!);
        var frozen = await content.ReadVerifiedAsync(fixture.TenantId.ToString(), Assert.IsType<StandardResponseBody>(descriptor.Body).Content);
        Assert.Equal(200, descriptor.HttpStatus);
        Assert.Equal(descriptor.HttpStatus, (int)response.StatusCode);
        Assert.Equal(frozen.ToArray(), await response.Content.ReadAsByteArrayAsync());
        Assert.Equal(descriptor.ContentType, response.Content.Headers.ContentType?.ToString());
    }

    sealed class MutablePermissions : IPermissionAuthorizer
    {
        public bool Allowed { get; set; } = true;
        public ValueTask<bool> IsAllowedAsync(Uuid tenantId, Uuid userId, Uuid memberId, string permission,
            CancellationToken ct = default) => ValueTask.FromResult(Allowed);
    }

    static async Task<Arranged> ArrangeAsync(WebApplicationFactory<Program> factory, HttpClient owner,
        HttpClient other)
    {
        var ownerUser = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(owner,
            $"operating-owner-{Guid.NewGuid():N}@example.com"), CultureInfo.InvariantCulture);
        var otherUser = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(other,
            $"operating-other-{Guid.NewGuid():N}@example.com"), CultureInfo.InvariantCulture);
        var (tenant, program) = (Uuid.CreateVersion4(), Uuid.CreateVersion4());
        var controlId = ControlDraft.IdFor(tenant, program, "AC-E2E");
        var effectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-60);
        var ownerMember = RbacIds.Member(tenant, ownerUser);
        var otherMember = RbacIds.Member(tenant, otherUser);
        await ControlOperationTestSupport.SeedAsync(factory, new Member(tenant, ownerUser), member => member.Register());
        await ControlOperationTestSupport.SeedAsync(factory, new Member(tenant, otherUser), member => member.Register());
        await ControlOperationTestSupport.SeedApprovedControlAsync(factory, tenant, program, controlId, ownerMember,
            effectiveFrom);
        return new Arranged($"/v1/controls/{controlId}", tenant, program, controlId,
            ownerMember, otherMember, effectiveFrom);
    }

    static StringContent Json(string value) => new(value, Encoding.UTF8, "application/json");

    static WebApplicationFactory<Program> Factory(IPermissionAuthorizer? permissions = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("BDGRZ_DEVELOPER_AUTH", "true");
            builder.UseSetting("Fitz:Endpoint", "ws://127.0.0.1:4090/ws");
            builder.UseSetting("Fitz:ApplicationName", "control-operating-tests");
            builder.ConfigureServices(services =>
            {
                InMemoryWebHost.RemoveInfrastructure(services);
                var store = new InMemoryEventStore();
                services.RemoveAll<IEventStore>();
                services.RemoveAll<IDomainEventReader>();
                services.AddSingleton<IEventStore>(store);
                services.AddSingleton<IDomainEventReader>(store);
                services.RemoveAll<IKvClient>();
                services.AddSingleton<IKvClient>(new InMemoryKvClient());
                services.RemoveAll<ITenantMembershipDirectoryReader>();
                services.AddSingleton<ITenantMembershipDirectoryReader>(new FixedMembershipDirectory(true));
                services.RemoveAll<ITenantActivity>();
                services.AddSingleton<ITenantActivity, ActiveTenant>();
                services.RemoveAll<IAccessGrantPermissionAuthorizer>();
                services.AddSingleton<IAccessGrantPermissionAuthorizer>(
                    new PermissionBackedAccessGrantPermissionAuthorizer(permissions ?? new RecordingPermissionAuthorizer(true)));
                services.RemoveAll<IProgramResourceScopeResolver>();
                services.AddSingleton(ProgramManagementServices.ResourceScopes());
            });
        });

    sealed record Arranged(string ControlPath, Uuid TenantId, Uuid ProgramId, Uuid ControlId, Uuid OwnerMember, Uuid ReviewerMember,
        DateOnly EffectiveFrom)
    {
        public string OccurrencesPath => $"/v1/control-occurrences?program_id={ProgramId}&control_id={ControlId}";

        public string Proposal(long expectedRevision, string rationale, bool adHoc = false)
        {
            object cadence = adHoc
                ? new { kind = "ad_hoc", due_within_days = 10 }
                : new
                {
                    kind = "recurring",
                    frequency = "monthly",
                    first_period_start = EffectiveFrom.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    due_within_days = 5,
                };
            return JsonSerializer.Serialize(new
            {
                program_id = ProgramId.ToString(),
                control_id = ControlId.ToString(),
                expected_revision = expectedRevision,
                control_version_id = ControlVersionIds.Initial(ControlId).ToString(),
                owner = new { kind = "member", id = OwnerMember.ToString() },
                reviewer_member_id = ReviewerMember.ToString(),
                cadence,
                effective_from = EffectiveFrom.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                rationale,
            });
        }
    }
}
