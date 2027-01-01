using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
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
using Badger.Features.AccessReviews.Commands;
using Badger.Features.AccessReviews.Processes;
using Badger.Features.Providers.Handlers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.AccessReviews.Tests;

public sealed class AccessReviewCompletionFailureBindingTests
{
    [Fact]
    public async Task ShouldKeepLaterCompletionAndHeldItemGivenEarlierCompletionFailureProof()
    {
        // Arrange
        await using var fixture = await AccessReviewFixture.CreateAsync();
        var (populationId, _) = await fixture.AcceptAsync(AccessReviewFixture.StandardFacts());
        await fixture.ClassifyStandardAsync(populationId);
        var launched = await fixture.LaunchAsync(populationId, fixture.ManagerMemberId, "Owner away.", fixture.ApproverMemberId);
        var view = await fixture.CampaignAsync(launched.CampaignId);
        foreach (var item in view.Items)
            await fixture.SendAsync(fixture.ManagerUserId, fixture.Decision(launched.CampaignId,
                item.Item.ItemId, 1, "keep", "Still needed."));
        var first = fixture.Completion(launched.CampaignId, 1);
        await fixture.SendAsync(fixture.ManagerUserId, first);
        var firstProcess = await fixture.StartCompletionAsync(launched.CampaignId, first.CommandId);
        var firstAbort = (AbortAccessReviewCampaignCompletion)await fixture.CompletionStepAsync(firstProcess,
            "abort", nameof(AbortAccessReviewCampaignCompletion));
        var canceled = await fixture.ReceiveAsync(firstAbort);
        Assert.True(canceled.IsSuccess, canceled.Error?.Message);
        var second = fixture.Completion(launched.CampaignId, 3);
        await fixture.SendAsync(fixture.ManagerUserId, second);
        var secondProcess = await fixture.StartCompletionAsync(launched.CampaignId, second.CommandId);
        var hold = await fixture.CompletionStepAsync(secondProcess, AccessReviewCompletionProcess.Acquire,
            nameof(AuthorizeAccessReviewItemCampaignCompletionUse), secondProcess.Targets[0]);
        var held = await fixture.ReceiveAsync(hold);
        Assert.True(held.IsSuccess, held.Error?.Message);
        var secondAbort = (AbortAccessReviewCampaignCompletion)await fixture.CompletionStepAsync(secondProcess,
            "abort", nameof(AbortAccessReviewCampaignCompletion));
        var heldItemId = AccessReviewBulkDecisionTests.ItemOf(secondProcess.Targets[0]);

        // Act
        var refused = await fixture.ReceiveAsync(secondAbort with { FailureProof = firstAbort.FailureProof });
        var owner = await fixture.CampaignAggregateAsync(launched.CampaignId);
        var itemOwner = await fixture.ItemAsync(launched.CampaignId, heldItemId);

        // Assert
        Assert.False(refused.IsSuccess, $"Earlier completion failure was accepted: {refused.Error?.Message}");
        Assert.Equal(RequestErrorKind.Conflict, refused.Error!.Kind);
        Assert.False(refused.Error.IsTransient);
        Assert.Equal(second.CommandId, owner.Pending!.Operation.RootOperationId);
        Assert.True(itemOwner.Uses.HasActiveUse);
        Assert.False(itemOwner.IsClosed);
    }
}
