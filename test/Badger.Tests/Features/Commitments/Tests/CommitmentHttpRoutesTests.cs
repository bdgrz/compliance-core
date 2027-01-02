using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Badger.Tests.E2E;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Commitments.Readers;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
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
using Badger.Features.Commitments.Aggregates;
using Badger.Features.Commitments.Projections;
using Badger.Features.Exports.Commands;
using Badger.Features.Programs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Commitments.Tests;

[Trait("Category", "WebIntegration")]
public sealed class CommitmentHttpRoutesTests
{
    [Fact]
    public async Task ShouldBindDistinctRoutesAndReplayOriginalResultsGivenCommitmentHttpLifecycle()
    {
        // Arrange
        await using var factory = ProviderHttpMcpTests.CreateFactory();
        using var client = factory.CreateClient();
        using var reviewerClient = factory.CreateClient();
        using var approverClient = factory.CreateClient();
        var author = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(client, "commitment-http-author@example.test"), CultureInfo.InvariantCulture);
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var service = Uuid.CreateVersion4();
        var id = CommitmentDraft.IdFor(tenant, program, "service_commitment", "SC-HTTP");
        await ProgramManagementServices.SeedAsync(factory.Services, new ProgramRules(tenant, program), owner =>
        {
            Assert.Null(owner.Create("Security", new ProgramPlan(null, null, null, null, null, null),
                RbacIds.Member(tenant, author), "Author", DateTimeOffset.UtcNow));
            return Result.Success;
        });
        await ProgramManagementServices.SeedAsync(factory.Services, new ProductClientServiceRules(tenant, service), owner =>
            owner.Create(program, "Service", "Purpose", "Owner", RbacIds.Member(tenant, author), "Author", DateTimeOffset.UtcNow));
        var path = $"/v1/commitment-drafts/{id}";
        var create = new { program_id = program.ToString(), service_id = service.ToString(), kind = "service_commitment", identifier = "SC-HTTP", statement = "First statement", context = "Context", source_reference = "MSA" };
        var revision = Uuid.CreateVersion4();
        var revise = new { program_id = program.ToString(), expected_revision = 1, statement = "Revised statement", context = "Context", source_reference = "MSA" };
        var review = Uuid.CreateVersion4();
        var approval = Uuid.CreateVersion4();
        var retirement = Uuid.CreateVersion4();

        // Act
        using var created = await client.ForTenant(tenant).PutAsJsonAsync(path, create, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        using var createReplay = await client.ForTenant(tenant).PutAsJsonAsync(path, create, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, createReplay.StatusCode);
        Assert.Equal(await created.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), await createReplay.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        using var revised = await client.ForTenant(tenant).PutAsJsonAsync($"{path}/draft-revisions/{revision}", revise, cancellationToken: TestContext.Current.CancellationToken);
        using var revisionReplay = await client.ForTenant(tenant).PutAsJsonAsync($"{path}/draft-revisions/{revision}", revise, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, revised.StatusCode);
        Assert.Equal(HttpStatusCode.OK, revisionReplay.StatusCode);
        await CatchUpAsync(factory.Services, tenant);
        using var historical = await client.ForTenant(tenant).GetAsync($"/v1/commitment-draft-revision?program_id={program}&draft_id={id}&revision=1", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, historical.StatusCode);
        using var original = JsonDocument.Parse(await historical.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("First statement", original.RootElement.GetProperty("statement").GetString());
        var reviewer = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(reviewerClient, "commitment-http-reviewer@example.test"), CultureInfo.InvariantCulture);
        Assert.NotEqual(author, reviewer);
        using var reviewed = await reviewerClient.ForTenant(tenant).PutAsJsonAsync($"{path}/reviews/{review}", new
        {
            program_id = program.ToString(),
            expected_revision = 2,
            outcome = "accept",
            rationale = "Verified source",
            owner_reference = "Owner",
            applicability = "applicable",
            interpretation = "supported",
            source_verified_reference = "MSA",
            source_evidence = "Signed MSA checked",
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(reviewed.StatusCode == HttpStatusCode.OK, await reviewed.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        await CatchUpAsync(factory.Services, tenant);
        var approver = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(approverClient, "commitment-http-approver@example.test"), CultureInfo.InvariantCulture);
        Assert.NotEqual(author, approver);
        Assert.NotEqual(reviewer, approver);
        using var preview = await client.ForTenant(tenant).GetAsync($"{path}/impact-preview?program_id={program}&expected_revision=2", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        using var impact = JsonDocument.Parse(await preview.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        using var approved = await approverClient.ForTenant(tenant).PutAsJsonAsync($"{path}/approvals/{approval}", new
        {
            program_id = program.ToString(),
            expected_revision = 2,
            accepted_review_decision_id = review.ToString(),
            effective_from = "2027-01-01",
            rationale = "Approved",
            impact_digest = impact.RootElement.GetProperty("digest").GetString(),
        }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        var retirementPath = $"/v1/commitments/{id}/retirements/{retirement}";
        var retire = new { program_id = program.ToString(), expected_revision = 2, effective_on = "2027-02-01", rationale = "Terms superseded" };
        using var retired = await client.ForTenant(tenant).PutAsJsonAsync(retirementPath, retire, cancellationToken: TestContext.Current.CancellationToken);
        var accepted = await ProgramManagementServices.HydrateAsync(factory.Services, new CommitmentDraft(tenant, id));
        using var retirementReplay = await client.ForTenant(tenant).PutAsJsonAsync(retirementPath, retire, cancellationToken: TestContext.Current.CancellationToken);
        using var wrongScope = await client.ForTenant(tenant).PutAsJsonAsync(retirementPath, retire with { program_id = Uuid.CreateVersion4().ToString() }, cancellationToken: TestContext.Current.CancellationToken);
        var current = await ProgramManagementServices.HydrateAsync(factory.Services, new CommitmentDraft(tenant, id));

        // Assert
        Assert.Equal(HttpStatusCode.OK, retired.StatusCode);
        Assert.Equal(HttpStatusCode.OK, retirementReplay.StatusCode);
        Assert.Equal("{}", await revised.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("{}", await revisionReplay.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("{}", await retired.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("{}", await retirementReplay.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.NotFound, wrongScope.StatusCode);
        Assert.True(current.IsRetired);
        Assert.Equal(accepted.CommittedStreamPosition, current.CommittedStreamPosition);
        Assert.Equal(2, current.Revision);
    }

    static async Task CatchUpAsync(IServiceProvider provider, Uuid tenant)
    {
        await using var scope = provider.CreateAsyncScope();
        var projection = scope.ServiceProvider.GetRequiredService<ICommitmentDraftDirectoryProjection>();
        var pattern = EventStreamPattern.ForPattern(tenant.ToString(), "commitment-drafts");
        var name = typeof(FitzCommitmentDraftDirectory).GetField("ProjectorName")?.GetRawConstantValue() as string ?? "CommitmentDraftDirectory";
        var previous = await scope.ServiceProvider.GetRequiredService<ICommitmentDraftDirectoryReader>().LoadCheckpointAsync(tenant);
        await using var batch = await projection.BeginAsync(new ProjectionBatchContext(new CheckpointIdentity(name, pattern), previous));
        var cursor = previous.Cursor;
        await foreach (var record in provider.GetRequiredService<IDomainEventReader>().ReadAsync(pattern, cursor, CancellationToken.None))
        {
            await projection.ApplyAsync(record.Event);
            cursor = record.NextCursor;
        }
        await batch.CommitAsync(new ProjectionCheckpoint(cursor));
    }
}
