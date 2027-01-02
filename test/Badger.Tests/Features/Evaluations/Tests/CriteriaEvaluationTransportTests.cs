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
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Criteria.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Readers;
using Badger.Features.Programs.Rules;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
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
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Models;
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
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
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
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Policies.Aggregates;
using Badger.Features.Programs.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Readers;
using Badger.Tests;
namespace Badger.Tests.Features.Evaluations.Tests;

/// <summary>
///     The twelve criteria, applicability, mapping and evaluation commands as identified 200 PUT operations: an exact
///     retry returns the original body, a changed intent under the same identity conflicts, and the retired POST
///     routes are gone.
/// </summary>
[Trait("Category", "WebIntegration")]
public sealed class CriteriaEvaluationTransportTests
{
    static readonly Guid EditionId = CriteriaCatalog.Platform.Edition.EditionId.ToGuid();

    [Fact]
    public async Task ShouldDescribeEveryRouteAsAnIdentifiedPutOperationGivenOpenApi()
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        var routes = new[]
        {
            "/v1/criteria-text-overlays/{command_id}",
            "/v1/control-mappings/{mapping_id}",
            "/v1/control-mappings/{mapping_id}/reviews/{command_id}",
            "/v1/control-mappings/{mapping_id}/retirements/{command_id}",
            "/v1/criterion-applicability/{decision_id}",
            "/v1/criterion-applicability/{decision_id}/reviews/{command_id}",
            "/v1/criterion-applicability/{decision_id}/withdrawals/{command_id}",
            "/v1/control-evaluations/{evaluation_id}",
            "/v1/controls/{control_id}/evaluations/{evaluation_id}/steps/{step_id}/results/{command_id}",
            "/v1/controls/{control_id}/evaluations/{evaluation_id}/deviations/{deviation_id}/dispositions/{command_id}",
            "/v1/controls/{control_id}/evaluations/{evaluation_id}/submissions/{command_id}",
            "/v1/controls/{control_id}/evaluations/{evaluation_id}/reviews/{command_id}",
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
            Assert.True(operation.GetProperty("responses").TryGetProperty("200", out _),
                route);
            Assert.False(operation.GetProperty("responses").TryGetProperty("202", out _), route);
        }

        foreach (var retired in new[]
                 {
                     "/v1/control-mappings", "/v1/criterion-applicability",
                     "/v1/controls/{control_id}/evaluations", "/v1/control-evaluations",
                     "/v1/control-mappings/{mapping_id}/reviews",
                     "/v1/criterion-applicability/{decision_id}/reviews",
                 })
            Assert.False(paths.TryGetProperty(retired, out var item) && item.TryGetProperty("post", out _), retired);
    }

    [Fact]
    public async Task ShouldReplayExactBodyAndConflictChangedIntentGivenOverlayRoute()
    {
        // Arrange
        await using var factory = Factory();
        using var editor = factory.CreateClient();
        var user = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(editor,
            $"overlay-editor-{Guid.NewGuid():N}@example.com"), CultureInfo.InvariantCulture);
        Assert.NotEqual(Uuid.Empty, user);
        var tenant = Uuid.CreateVersion4();
        var path = $"/v1/criteria-text-overlays/{Guid.NewGuid()}";
        var scoped = editor.ForTenant(tenant);
        var body = $$"""{"edition_id":"{{EditionId}}","identifier":"CC6.1","expected_revision":0,"content":{"text":"Supplied wording.","supplier":"Supplier","license_reference":"License 1","usage_flags":{"display":true,"export":false} } }""";

        // Act
        using var first = await scoped.PutAsync(path, Json(body), cancellationToken: TestContext.Current.CancellationToken);
        var firstText = await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var again = await scoped.PutAsync(path, Json(body), cancellationToken: TestContext.Current.CancellationToken);
        using var changed = await scoped.PutAsync(path, Json(body.Replace("Supplied wording.", "Other wording.",
            StringComparison.Ordinal)), cancellationToken: TestContext.Current.CancellationToken);
        using var stale = await scoped.PutAsync(
            $"/v1/criteria-text-overlays/{Guid.NewGuid()}",
            Json(body), cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(firstText, await again.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        using var document = JsonDocument.Parse(firstText);
        Assert.Equal(1, document.RootElement.GetProperty("revision").GetInt64());
        Assert.Equal("CC6.1", document.RootElement.GetProperty("identifier").GetString());
    }

    [Fact]
    public async Task ShouldReplayExactBodyAndConflictChangedIntentGivenMappingAndApplicabilityRoutes()
    {
        // Arrange
        await using var factory = Factory();
        using var author = factory.CreateClient();
        using var reviewer = factory.CreateClient();
        var arranged = await ArrangeAsync(factory, author, reviewer, selectEdition: true);
        var (authorClient, reviewerClient) = (author.ForTenant(arranged.Tenant), reviewer.ForTenant(arranged.Tenant));
        var mappingId = Guid.NewGuid();
        var mappingPath = $"/v1/control-mappings/{mappingId}";
        var mapping = $$"""{"program_id":"{{arranged.Program}}","control_id":"{{arranged.ControlId}}","control_version_id":"{{ControlVersionIds.Initial(arranged.ControlId)}}","edition_id":"{{EditionId}}","criterion_identifier":"CC6.1","expected_revision":0,"rationale":"Access reviews restrict access.","applicability_explanation":"All production systems."}""";
        var decisionId = Guid.NewGuid();
        var decisionPath = $"/v1/criterion-applicability/{decisionId}";
        var decision = $$"""{"program_id":"{{arranged.Program}}","edition_id":"{{EditionId}}","criterion_identifier":"CC6.2","expected_revision":0,"rationale":"No accounts are approved."}""";

        // Act
        using var proposed = await authorClient.PutAsync(mappingPath, Json(mapping), cancellationToken: TestContext.Current.CancellationToken);
        var proposedText = await proposed.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var proposedAgain = await authorClient.PutAsync(mappingPath, Json(mapping), cancellationToken: TestContext.Current.CancellationToken);
        using var changedProposal = await authorClient.PutAsync(mappingPath, Json(mapping.Replace("restrict access.",
            "restrict everything.", StringComparison.Ordinal)), cancellationToken: TestContext.Current.CancellationToken);
        var reviewPath = $"{mappingPath}/reviews/{Guid.NewGuid()}";
        var review = $$"""{"program_id":"{{arranged.Program}}","expected_revision":1,"outcome":"accept","rationale":"The rationale matches the criterion."}""";
        using var reviewed = await reviewerClient.PutAsync(reviewPath, Json(review), cancellationToken: TestContext.Current.CancellationToken);
        using var reviewedAgain = await reviewerClient.PutAsync(reviewPath, Json(review), cancellationToken: TestContext.Current.CancellationToken);
        using var changedReview = await reviewerClient.PutAsync(reviewPath, Json(review.Replace("matches", "differs",
            StringComparison.Ordinal)), cancellationToken: TestContext.Current.CancellationToken);
        using var proposedAfterReview = await authorClient.PutAsync(mappingPath, Json(mapping), cancellationToken: TestContext.Current.CancellationToken);
        using var decided = await authorClient.PutAsync(decisionPath, Json(decision), cancellationToken: TestContext.Current.CancellationToken);
        var decidedText = await decided.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var decidedAgain = await authorClient.PutAsync(decisionPath, Json(decision), cancellationToken: TestContext.Current.CancellationToken);
        using var changedDecision = await authorClient.PutAsync(decisionPath, Json(decision.Replace("approved",
            "allowed", StringComparison.Ordinal)), cancellationToken: TestContext.Current.CancellationToken);
        var decisionReviewPath = $"{decisionPath}/reviews/{Guid.NewGuid()}";
        using var decisionReviewed = await reviewerClient.PutAsync(decisionReviewPath, Json(review), cancellationToken: TestContext.Current.CancellationToken);
        using var withdrawn = await authorClient.PutAsync($"{decisionPath}/withdrawals/{Guid.NewGuid()}",
            Json($$"""{"program_id":"{{arranged.Program}}","expected_revision":2,"rationale":"The service now approves accounts."}"""), cancellationToken: TestContext.Current.CancellationToken);
        using var retired = await reviewerClient.PutAsync($"{mappingPath}/retirements/{Guid.NewGuid()}",
            Json($$"""{"program_id":"{{arranged.Program}}","expected_revision":2,"rationale":"The control no longer addresses access."}"""), cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, proposed.StatusCode);
        Assert.Equal(proposedText, await proposedAgain.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.Conflict, changedProposal.StatusCode);
        Assert.Equal(HttpStatusCode.OK, reviewed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, reviewedAgain.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, changedReview.StatusCode);
        Assert.Equal(proposedText, await proposedAfterReview.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.OK, decided.StatusCode);
        Assert.Equal(decidedText, await decidedAgain.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.Conflict, changedDecision.StatusCode);
        Assert.Equal(HttpStatusCode.OK, decisionReviewed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, withdrawn.StatusCode);
        Assert.Equal(HttpStatusCode.OK, retired.StatusCode);
        using var registration = JsonDocument.Parse(proposedText);
        Assert.Equal(mappingId.ToString(), registration.RootElement.GetProperty("mapping_id").GetString());
        Assert.Equal(1, registration.RootElement.GetProperty("revision").GetInt64());
    }

    [Fact]
    public async Task ShouldReplayExactBodyAndConflictChangedIntentGivenEvaluationRoutes()
    {
        // Arrange
        await using var factory = Factory();
        using var owner = factory.CreateClient();
        using var reviewer = factory.CreateClient();
        var arranged = await ArrangeAsync(factory, owner, reviewer, selectEdition: false);
        var (ownerClient, reviewerClient) = (owner.ForTenant(arranged.Tenant), reviewer.ForTenant(arranged.Tenant));
        var scope = $"\"program_id\":\"{arranged.Program}\",\"control_id\":\"{arranged.ControlId}\"";
        var steps = """[{"assertion":"design","method":"inspection","inspected_items":[{"kind":"policy","reference":"policy/access-review","version":"v3"}],"expected_condition":"Policy requires a review."},{"assertion":"implementation","method":"reperformance","inspected_items":[{"kind":"artifact","reference":"exports/q3.csv","version":"sha256:ab12"}],"expected_condition":"Every leaver was removed."},{"assertion":"evidence_sufficiency","method":"inspection","inspected_items":[{"kind":"artifact","reference":"exports/q3.csv","version":"sha256:ab12"}],"expected_condition":"The export is complete."}]""";
        using var plan = await ownerClient.PostAsync($"/v1/controls/{arranged.ControlId}/evaluation-plan/versions", Json(
            $$"""{"program_id":"{{arranged.Program}}","control_version_id":"{{ControlVersionIds.Initial(arranged.ControlId)}}","expected_version":0,"objective":"Evaluate the control.","steps":{{steps}},"tester_independence_required":false}"""), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, plan.StatusCode);
        var planVersion = JsonElement.Parse(await plan.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))
            .GetProperty("plan_version_id").GetString();
        var evaluationId = Guid.NewGuid();
        var startPath = $"/v1/control-evaluations/{evaluationId}";
        var evaluationPath = $"/v1/controls/{arranged.ControlId}/evaluations/{evaluationId}";
        var start = $$"""{{{scope}},"plan_version_id":"{{planVersion}}"}""";

        // Act
        using var started = await ownerClient.PutAsync(startPath, Json(start), cancellationToken: TestContext.Current.CancellationToken);
        var startedText = await started.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var startedAgain = await ownerClient.PutAsync(startPath, Json(start), cancellationToken: TestContext.Current.CancellationToken);
        using var changedStart = await ownerClient.PutAsync(startPath,
            Json($$"""{{{scope}},"plan_version_id":"{{planVersion}}","retest_of_evaluation_id":"{{Guid.NewGuid()}}"}"""), cancellationToken: TestContext.Current.CancellationToken);
        var stepIds = JsonElement.Parse(startedText).GetProperty("steps").EnumerateArray()
            .Select(static step => step.GetProperty("step_id").GetString()!).ToArray();
        var texts = new List<string>();
        var first = $$"""{"program_id":"{{arranged.Program}}","expected_revision":1,"result":"met","rationale":"Inspected the exact items.","inspected_items":[{"kind":"policy","reference":"policy/access-review","version":"v3"}]}""";
        var firstStepPath = $"{evaluationPath}/steps/{stepIds[0]}/results/{Guid.NewGuid()}";
        using var recorded = await ownerClient.PutAsync(firstStepPath, Json(first), cancellationToken: TestContext.Current.CancellationToken);
        texts.Add(await recorded.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        using var recordedAgain = await ownerClient.PutAsync(firstStepPath, Json(first), cancellationToken: TestContext.Current.CancellationToken);
        using var changedStep = await ownerClient.PutAsync(firstStepPath, Json(first.Replace("exact", "other",
            StringComparison.Ordinal)), cancellationToken: TestContext.Current.CancellationToken);
        var revision = 2;
        foreach (var index in new[] { 1, 2 })
        {
            using var step = await ownerClient.PutAsync($"{evaluationPath}/steps/{stepIds[index]}/results/{Guid.NewGuid()}",
                Json($$"""{"program_id":"{{arranged.Program}}","expected_revision":{{revision}},"result":"met","rationale":"Inspected.","inspected_items":[{"kind":"artifact","reference":"exports/q3.csv","version":"sha256:ab12"}]}"""), cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, step.StatusCode);
            revision++;
        }

        var submitPath = $"{evaluationPath}/submissions/{Guid.NewGuid()}";
        var submit = $$"""{"program_id":"{{arranged.Program}}","expected_revision":{{revision}},"conclusions":[{"assertion":"design","conclusion":"effective","rationale":"Design."},{"assertion":"implementation","conclusion":"effective","rationale":"Implementation."},{"assertion":"evidence_sufficiency","conclusion":"effective","rationale":"Evidence."}]}""";
        using var submitted = await ownerClient.PutAsync(submitPath, Json(submit), cancellationToken: TestContext.Current.CancellationToken);
        var submittedText = await submitted.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var submittedAgain = await ownerClient.PutAsync(submitPath, Json(submit), cancellationToken: TestContext.Current.CancellationToken);
        using var changedSubmit = await ownerClient.PutAsync(submitPath, Json(submit.Replace("Design.", "Other.",
            StringComparison.Ordinal)), cancellationToken: TestContext.Current.CancellationToken);
        var reviewPath = $"{evaluationPath}/reviews/{Guid.NewGuid()}";
        var review = $$"""{"program_id":"{{arranged.Program}}","expected_revision":{{revision + 1}},"decision":"accepted","rationale":"Independent review."}""";
        using var reviewed = await reviewerClient.PutAsync(reviewPath, Json(review), cancellationToken: TestContext.Current.CancellationToken);
        var reviewedText = await reviewed.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var reviewedAgain = await reviewerClient.PutAsync(reviewPath, Json(review), cancellationToken: TestContext.Current.CancellationToken);
        using var changedReview = await reviewerClient.PutAsync(reviewPath, Json(review.Replace("Independent",
            "Hasty", StringComparison.Ordinal)), cancellationToken: TestContext.Current.CancellationToken);
        using var startedLast = await ownerClient.PutAsync(startPath, Json(start), cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        Assert.Equal(startedText, await startedAgain.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(startedText, await startedLast.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.Conflict, changedStart.StatusCode);
        Assert.Equal(HttpStatusCode.OK, recorded.StatusCode);
        Assert.Equal(texts[0], await recordedAgain.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.Conflict, changedStep.StatusCode);
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        Assert.Equal(submittedText, await submittedAgain.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.Conflict, changedSubmit.StatusCode);
        Assert.Equal(HttpStatusCode.OK, reviewed.StatusCode);
        Assert.Equal(reviewedText, await reviewedAgain.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.Conflict, changedReview.StatusCode);
        using var final = JsonDocument.Parse(reviewedText);
        Assert.Equal("accepted", final.RootElement.GetProperty("state").GetString());
        Assert.Equal(1, JsonElement.Parse(startedText).GetProperty("revision").GetInt64());
    }

    static async Task<Arranged> ArrangeAsync(WebApplicationFactory<Program> factory, HttpClient first, HttpClient second,
        bool selectEdition)
    {
        var firstUser = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(first,
            $"criteria-first-{Guid.NewGuid():N}@example.com"), CultureInfo.InvariantCulture);
        var secondUser = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(second,
            $"criteria-second-{Guid.NewGuid():N}@example.com"), CultureInfo.InvariantCulture);
        var (tenant, program) = (Uuid.CreateVersion4(), Uuid.CreateVersion4());
        var controlId = ControlDraft.IdFor(tenant, program, "AC-E2E");
        var firstMember = RbacIds.Member(tenant, firstUser);
        await ControlOperationTestSupport.SeedAsync(factory, new Member(tenant, firstUser), member => member.Register());
        await ControlOperationTestSupport.SeedAsync(factory, new Member(tenant, secondUser), member => member.Register());
        await ControlOperationTestSupport.SeedApprovedControlAsync(factory, tenant, program, controlId, firstMember,
            DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-60));
        if (selectEdition)
        {
            var admin = Uuid.CreateVersion4();
            var now = DateTimeOffset.UtcNow;
            await ControlOperationTestSupport.SeedAsync(factory, new ProgramRules(tenant, program), item =>
                Command(item.Create("SOC 2", new ProgramPlan(null, null, null, null, null, null), admin, "Admin", now)));
            await ControlOperationTestSupport.SeedAsync(factory, new ProgramRules(tenant, program), item =>
                Command(item.SelectCriteriaEdition(1, CriteriaCatalog.Platform.Edition.EditionId, admin, "Admin", now)));
        }

        return new Arranged(tenant, program, controlId);
    }

    static Result Command(Badger.Features.Versioning.Models.CommandFailure? failure) => failure is null
        ? Result.Success
        : Result.Failure(new RequestError(RequestErrorKind.Conflict, failure.Message!));

    static StringContent Json(string value) => new(value, Encoding.UTF8, "application/json");

    static WebApplicationFactory<Program> Factory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("BDGRZ_DEVELOPER_AUTH", "true");
            builder.UseSetting("Fitz:Endpoint", "ws://127.0.0.1:4090/ws");
            builder.UseSetting("Fitz:ApplicationName", "criteria-evaluation-tests");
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
                    new PermissionBackedAccessGrantPermissionAuthorizer(new RecordingPermissionAuthorizer(true)));
                services.RemoveAll<IProgramResourceScopeResolver>();
                services.AddSingleton(ProgramManagementServices.ResourceScopes());
            });
        });

    sealed record Arranged(Uuid Tenant, Uuid Program, Uuid ControlId);
}
