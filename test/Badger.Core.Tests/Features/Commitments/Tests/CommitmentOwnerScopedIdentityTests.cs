using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Commitments.Readers;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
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
using Badger.Tests.Features.AuditPopulations.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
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
using Badger.Tests.Features.Retention.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Commitments.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Commitments.Tests;

public sealed class CommitmentOwnerScopedIdentityTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldKeepBothDraftDecisionsDiscoverableGivenReusedLocalReviewOrApprovalId(bool sharedApproval)
    {
        // Arrange
        await using var native = new CommitmentProjectionScenario();
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var shared = Uuid.CreateVersion4();
        var author = Uuid.CreateVersion4();
        var reviewer = Uuid.CreateVersion4();
        var approver = Uuid.CreateVersion4();
        var now = new DateTimeOffset(2026, 10, 24, 12, 0, 0, TimeSpan.Zero);
        var drafts = new List<Uuid>();
        foreach (var identifier in new[] { "SC-ONE", "SC-TWO" })
        {
            var draft = CommitmentDraft.IdFor(tenant, program, "service_commitment", identifier);
            drafts.Add(draft);
            var rules = new CommitmentRules(tenant, draft);
            Assert.True(rules.Create(program, Uuid.CreateVersion4(), Uuid.CreateVersion4(), "service_commitment", identifier,
                "Protect customer data", "Security commitment", "MSA 4.1", author, "Author", now).IsSuccess);
            var review = sharedApproval ? Uuid.CreateVersion4() : shared;
            Assert.Null(rules.Review(program, 1, review, "accept", "Security owner", "applicable", "supported",
                null, "Verified source", reviewer, "Reviewer", now.AddMinutes(1),
                sourceVerifiedReference: "MSA 4.1", sourceEvidence: "Checked the signed MSA"));
            Assert.Null(rules.Approve(program, 1, sharedApproval ? shared : Uuid.CreateVersion4(), review,
                new DateOnly(2027, 1, 1), "Independent approval", "impact", approver, "Approver", now.AddMinutes(2)));
            await native.PublishAsync(rules);
        }
        var directory = new FitzCommitmentDraftDirectory(native.Kv, native.Commitments);

        // Act
        await native.ProjectAsync(directory, directory.ApplyAsync, FitzCommitmentDraftDirectory.ProjectorName, tenant);

        // Assert
        foreach (var draft in drafts)
        {
            var decisions = await directory.ListDecisionsAsync(tenant, draft, 10, null, TestContext.Current.CancellationToken);
            Assert.Equal(2, decisions.Items.Length);
            Assert.All(decisions.Items, decision => Assert.Equal(draft, decision.DraftId));
            Assert.Single(decisions.Items, decision => decision.DecisionId == shared);
            Assert.Equal(draft, (await directory.GetVersionAsync(tenant, draft, 1, TestContext.Current.CancellationToken))?.DraftId);
            Assert.Equal(draft, (await directory.GetDecisionAsync(tenant, draft, shared, TestContext.Current.CancellationToken))?.DraftId);
        }
        Assert.Null(await directory.GetDecisionAsync(tenant, Uuid.CreateVersion4(), shared, TestContext.Current.CancellationToken));
        Assert.Null(await directory.GetDecisionAsync(Uuid.CreateVersion4(), drafts[0], shared, TestContext.Current.CancellationToken));
    }
}
