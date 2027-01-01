using System.Collections;
using System.Reflection;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.Providers.Handlers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.AccessReviews.Tests;

public sealed class AccessReviewNativeBoundaryTests
{
    [Fact]
    public async Task ShouldKeepBoundedItemAuthorityGivenManyValidPersonalDecisions()
    {
        // Arrange
        await using var fixture = await AccessReviewFixture.CreateAsync();
        var (campaignId, selected) = await AccessReviewBulkDecisionTests.LaunchedAsync(fixture);
        var itemId = selected[0];
        for (var index = 0; index < 64; index++)
            await fixture.SendAsync(fixture.ReviewerUserId, fixture.Decision(campaignId, itemId,
                await fixture.ItemRevisionAsync(campaignId, itemId), "keep", $"Reviewed justification {index + 1}."));

        // Act
        var owner = await fixture.ItemAsync(campaignId, itemId);
        var retained = typeof(AccessReviewItem).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Where(field => field.GetValue(owner) is ICollection { Count: > 1 }).ToArray();

        // Assert
        Assert.Empty(retained);
        Assert.Equal(65, owner.Revision);
        Assert.False(owner.IsClosed);
        Assert.False(owner.Uses.HasActiveUse);
    }

    [Fact]
    public async Task ShouldKeepBoundedCampaignAuthorityGivenManyAdmittedIndependentBatches()
    {
        // Arrange
        await using var fixture = await AccessReviewFixture.CreateAsync();
        var (campaignId, selected) = await AccessReviewBulkDecisionTests.LaunchedAsync(fixture);
        for (var index = 0; index < 32; index++)
            await fixture.AdmitBulkAsync(fixture.ReviewerUserId, campaignId, selected);

        // Act
        var owner = await fixture.CampaignAggregateAsync(campaignId);
        var retained = typeof(AccessReviewCampaign).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Where(field => field.GetValue(owner) is ICollection { Count: > 1 }).ToArray();

        // Assert
        Assert.Empty(retained);
        Assert.Equal(33, owner.Revision);
        Assert.NotNull(owner.Launched);
        Assert.Null(owner.Closed);
    }
}
