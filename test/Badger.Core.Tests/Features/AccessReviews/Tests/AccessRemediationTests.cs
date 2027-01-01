using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessReviews.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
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
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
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
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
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
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Handlers;
using Badger.Features.Snapshots.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.AccessReviews.Tests;

public sealed class AccessRemediationTests
{
    [Fact]
    public async Task ShouldBlockCompletionUntilLaterPopulationVerifiesGivenRevokeDecision()
    {
        // Arrange
        await using var fixture = await AccessReviewFixture.CreateAsync();
        var (populationId, _) = await fixture.AcceptAsync(AccessReviewFixture.StandardFacts());
        await fixture.ClassifyStandardAsync(populationId);
        var launched = await fixture.LaunchAsync(populationId, fixture.ManagerMemberId, "Owner away.",
            fixture.ApproverMemberId);
        var campaign = await fixture.CampaignAsync(launched.CampaignId);
        var raeAdmin = AccessReviewCampaignTests.ItemId(campaign, "rae", "admin");
        foreach (var item in campaign.Items.Where(item => item.Item.ItemId != raeAdmin))
            await fixture.SendAsync(fixture.ManagerUserId, fixture.Decision(launched.CampaignId, item.Item.ItemId, 1,
                "keep", "Still needed."));

        // Act
        var blocked = await fixture.FailAsync(fixture.ManagerUserId, fixture.Completion(launched.CampaignId, 1),
            RequestErrorKind.Conflict);
        await fixture.SendAsync(fixture.ManagerUserId, fixture.Decision(launched.CampaignId, raeAdmin, 1, "revoke",
            "Rae changed teams."));
        await fixture.SendAsync(fixture.ApproverUserId, fixture.Change(launched.CampaignId, raeAdmin, 2, "JIRA-42",
            "Removed AdministratorAccess in the console."));
        var stillBlocked = await fixture.FailAsync(fixture.ManagerUserId, fixture.Completion(launched.CampaignId, 1),
            RequestErrorKind.Conflict);
        var (unchangedId, _) = await fixture.AcceptAsync(AccessReviewFixture.StandardFacts(),
            DateTimeOffset.UtcNow);
        var unchanged = await fixture.FailAsync(fixture.ManagerUserId,
            fixture.Verification(launched.CampaignId, raeAdmin, 3, unchangedId), RequestErrorKind.Conflict);
        var (laterId, _) = await fixture.AcceptAsync(AccessReviewFixture.StandardFacts(raeHasAdmin: false),
            DateTimeOffset.UtcNow);
        var verified = await fixture.SendAsync(fixture.ManagerUserId,
            fixture.Verification(launched.CampaignId, raeAdmin, 3, laterId));
        var (acknowledgment, process) = await fixture.CompleteAsync(fixture.ManagerUserId, launched.CampaignId, 1,
            attestation: "All decisions recorded and verified.");
        var completed = await fixture.CampaignAsync(launched.CampaignId);
        var final = await ProgramManagementServices.HydrateAsync(fixture.Provider,
            new PopulationSnapshot(fixture.TenantId, completed.Completion!.SnapshotId));

        // Assert
        Assert.Contains("unresolved", blocked.Message, StringComparison.Ordinal);
        Assert.Contains("remediation", stillBlocked.Message, StringComparison.Ordinal);
        Assert.Contains("unchanged", unchanged.Message, StringComparison.Ordinal);
        Assert.Equal("removed", verified.Outcome);
        Assert.Equal(laterId, verified.PopulationId);
        Assert.Equal(ProcessState.Completed, process.State);
        Assert.Equal(process.Key.RootOperationId, acknowledgment.OperationId);
        Assert.Equal("completed", completed.Status);
        Assert.Equal(3, completed.Revision);
        var rae = Assert.Single(completed.Items, item => item.Item.ItemId == raeAdmin);
        Assert.Equal("verified", rae.RemediationStatus);
        Assert.Single(rae.ProviderChanges);
        Assert.True(final.HasIntactContent);
        Assert.Equal(AccessReviewCampaignContent.ResultKind, final.Kind);
        Assert.Equal(completed.Items.Count + 1, final.RowCount);
        Assert.Equal("All decisions recorded and verified.", completed.Completion.Attestation);
        var late = await fixture.FailAsync(fixture.ManagerUserId, fixture.Decision(launched.CampaignId, raeAdmin,
            rae.Revision, "keep", "Late."), RequestErrorKind.Conflict);
        Assert.Contains("completed campaign cannot change", late.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ShouldRefuseDecisionRevisionGivenVerifiedItemInLaunchedCampaign()
    {
        // Arrange
        await using var fixture = await AccessReviewFixture.CreateAsync();
        var (population, _) = await fixture.AcceptAsync(AccessReviewFixture.StandardFacts());
        await fixture.ClassifyStandardAsync(population);
        var launched = await fixture.LaunchAsync(population, fixture.ManagerMemberId, "Owner away.",
            fixture.ApproverMemberId);
        var campaign = await fixture.CampaignAsync(launched.CampaignId);
        var itemId = AccessReviewCampaignTests.ItemId(campaign, "rae", "admin");
        await fixture.SendAsync(fixture.ManagerUserId,
            fixture.Decision(launched.CampaignId, itemId, 1, "revoke", "No longer needed."));
        var (later, _) = await fixture.AcceptAsync(AccessReviewFixture.StandardFacts(raeHasAdmin: false),
            DateTimeOffset.UtcNow);
        await fixture.SendAsync(fixture.ManagerUserId, fixture.Verification(launched.CampaignId, itemId, 2, later));
        var before = await fixture.CampaignAsync(launched.CampaignId);

        // Act
        var refused = await fixture.FailAsync(fixture.ManagerUserId,
            fixture.Decision(launched.CampaignId, itemId, 3, "keep", "Changed my mind."), RequestErrorKind.Conflict);
        var after = await fixture.CampaignAsync(launched.CampaignId);

        // Assert
        Assert.Contains("verified", refused.Message, StringComparison.Ordinal);
        Assert.Equal("active", after.Status);
        var original = before.Items.Single(item => item.Item.ItemId == itemId);
        var current = after.Items.Single(item => item.Item.ItemId == itemId);
        Assert.Equal(original.Revision, current.Revision);
        Assert.Equal(original.Decision, current.Decision);
        Assert.Equal(original.Verification, current.Verification);
        Assert.Equal(original.DecisionHistory.Count, current.DecisionHistory.Count);
    }

    [Fact]
    public async Task ShouldCompleteWithApprovedExceptionGivenUnverifiedModifyDecision()
    {
        // Arrange
        await using var fixture = await AccessReviewFixture.CreateAsync();
        var (populationId, _) = await fixture.AcceptAsync(AccessReviewFixture.StandardFacts());
        await fixture.ClassifyStandardAsync(populationId);
        var launched = await fixture.LaunchAsync(populationId, fixture.ManagerMemberId, "Owner away.",
            fixture.ApproverMemberId);
        var campaign = await fixture.CampaignAsync(launched.CampaignId);
        var botDeploy = AccessReviewCampaignTests.ItemId(campaign, "bot", "deploy");
        foreach (var item in campaign.Items)
            await fixture.SendAsync(fixture.ManagerUserId, fixture.Decision(launched.CampaignId, item.Item.ItemId, 1,
                item.Item.ItemId == botDeploy ? "modify" : "keep", "Reviewed."));

        // Act
        var reviewerException = await fixture.FailAsync(fixture.ManagerUserId,
            fixture.Exception(launched.CampaignId, botDeploy, 2, "Vendor fix pending."), RequestErrorKind.Forbidden);
        var exception = await fixture.SendAsync(fixture.ApproverUserId, fixture.Exception(launched.CampaignId,
            botDeploy, 2, "Vendor fix pending.", DateTimeOffset.UtcNow.AddDays(30)));
        var (_, process) = await fixture.CompleteAsync(fixture.ManagerUserId, launched.CampaignId,
            attestation: "Completed with one approved exception.");
        var completed = await fixture.CampaignAsync(launched.CampaignId);

        // Assert
        Assert.NotNull(reviewerException);
        Assert.Equal(ProcessState.Completed, process.State);
        Assert.Equal("excepted", Assert.Single(completed.Items, item => item.Item.ItemId == botDeploy)
            .RemediationStatus);
        Assert.Equal(exception.ExceptionId, completed.Items.Single(item => item.Item.ItemId == botDeploy)
            .Exception!.ExceptionId);
        Assert.NotEqual(Uuid.Empty, completed.Completion!.SnapshotId);
    }
}
