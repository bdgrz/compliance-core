using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessReviews.Readers;
using Badger.Features.AccessReviews.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Models;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.Features.AccessReviews.Tests;

public sealed class FitzAccessReviewCampaignImpactDirectoryTests
{
    [Fact]
    public async Task ShouldIndexHistoricalCampaignSystemsAndReadCurrentCompletionGivenReplay()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var campaignId = Uuid.CreateVersion4();
        var firstSystemInstanceId = Uuid.CreateVersion4();
        var secondSystemInstanceId = Uuid.CreateVersion4();
        var snapshotId = Uuid.CreateVersion4();
        var finalSnapshotId = Uuid.CreateVersion4();
        var launchedAt = new DateTimeOffset(2026, 10, 11, 12, 0, 0, TimeSpan.Zero);
        var completedAt = launchedAt.AddDays(1);
        var actor = ActorReference.ForMember(Uuid.CreateVersion4(), "Review owner");
        var content = AccessReviewCampaignFacts.NewStore();
        var launched = await AccessReviewCampaignFacts.LaunchedAsync(content, tenantId, campaignId,
            "Quarterly access review", launchedAt.AddDays(14), snapshotId, new string('a', 64), [],
            [Item(firstSystemInstanceId), Item(firstSystemInstanceId), Item(secondSystemInstanceId)], actor,
            launchedAt);
        var completed = await AccessReviewCampaignFacts.CompletedAsync(content, tenantId, campaignId, 2,
            new AccessReviewCampaignCompletionView(finalSnapshotId, new string('b', 64), "No exceptions remain.",
                actor, completedAt), actor);
        var directory = new FitzAccessReviewCampaignImpactDirectory(new InMemoryKvClient(), content);
        var identity = new CheckpointIdentity(AccessReviewCampaignImpactSchema.Projector,
            AccessReviewCampaignImpactSchema.Pattern(tenantId));

        // Act
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(identity,
            ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(launched, TestContext.Current.CancellationToken);
            await directory.ApplyAsync(completed, TestContext.Current.CancellationToken);
            await directory.ApplyAsync(launched, TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }
        var firstSystemReferences = await directory.ListBySystemInstanceAsync(tenantId,
            firstSystemInstanceId, 10, null, TestContext.Current.CancellationToken);
        var secondSystemReferences = await directory.ListBySystemInstanceAsync(tenantId,
            secondSystemInstanceId, 10, null, TestContext.Current.CancellationToken);
        var summary = await directory.GetCampaignAsync(tenantId, campaignId, TestContext.Current.CancellationToken);
        var otherTenantReferences = await directory.ListBySystemInstanceAsync(Uuid.CreateVersion4(),
            firstSystemInstanceId, 10, null, TestContext.Current.CancellationToken);

        // Assert
        var firstReference = Assert.Single(firstSystemReferences.Items);
        var secondReference = Assert.Single(secondSystemReferences.Items);
        Assert.Equal(campaignId, firstReference.CampaignId);
        Assert.Equal(campaignId, secondReference.CampaignId);
        Assert.Equal(launchedAt, firstReference.LaunchedAt);
        Assert.Equal(AccessReviewCampaign.Completed, summary?.Status);
        Assert.Equal(finalSnapshotId, summary?.FinalSnapshotId);
        Assert.Equal(completedAt, summary?.CompletedAt);
        Assert.Empty(otherTenantReferences.Items);
    }

    static AccessReviewItemView Item(Uuid systemInstanceId) => new(Uuid.CreateVersion4(),
        Uuid.CreateVersion4(), Uuid.CreateVersion4(), systemInstanceId, Uuid.CreateVersion4(),
        "provider-subject", "user", "Employee", "confidential", Uuid.CreateVersion4(),
        [Uuid.CreateVersion4()], "payroll-role", "role", "Payroll role", true, "none", [], null);
}
