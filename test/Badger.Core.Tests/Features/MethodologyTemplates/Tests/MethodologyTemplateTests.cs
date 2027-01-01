using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.MethodologyTemplates.Aggregates;
using Badger.Features.MethodologyTemplates.Commands;
using Badger.Features.MethodologyTemplates.Models;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.Features.MethodologyTemplates.Tests;

public sealed class MethodologyTemplateTests
{
    static readonly Uuid TemplateId = Uuid.CreateVersion4();
    static readonly Uuid AuthorId = Uuid.CreateVersion4();
    static readonly Uuid ReviewerId = Uuid.CreateVersion4();
    static readonly Uuid ApproverId = Uuid.CreateVersion4();
    static readonly DateTimeOffset Now = new(2026, 10, 18, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ShouldPublishIndependentlyReviewedImmutableVersionAndRetainAuthorshipGivenSuccessiveDraft()
    {
        // Arrange
        await using var template = new MethodologyTemplateScenario(Now);

        // Act
        var created = await template.CreateAsync(new CreateMethodologyTemplate(TemplateId, Content("initial"),
            "Initial version."), AuthorId);
        template.Clock.Now = Now.AddMinutes(1);
        var selfReview = await template.ReviewAsync(new ReviewMethodologyTemplate(Uuid.CreateVersion4(), TemplateId,
            1, "approved", "Ready for independent review."), AuthorId);
        template.Clock.Now = Now.AddMinutes(2);
        var reviewed = await template.ReviewAsync(new ReviewMethodologyTemplate(Uuid.CreateVersion4(), TemplateId,
            1, "approved", "Checked for client identifiers and license scope."), ReviewerId);
        template.Clock.Now = Now.AddMinutes(3);
        var published = await template.PublishAsync(new ApproveMethodologyTemplateVersion(Uuid.CreateVersion4(),
            TemplateId, 1, "Approved for platform use."), ApproverId);
        var priorVersion = Assert.Single((await template.Views.ReadAsync(TemplateId, TestContext.Current.CancellationToken))!.Versions);
        template.Clock.Now = Now.AddMinutes(4);
        var revised = await template.ReviseAsync(new ReviseMethodologyTemplateDraft(Uuid.CreateVersion4(),
            TemplateId, 3, Content("successor"), "Updated onboarding control."), AuthorId);
        var view = await template.Views.ReadAsync(TemplateId, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(created.IsSuccess, created.Error?.Message);
        Assert.Equal(RequestErrorKind.Forbidden, selfReview.Error?.Kind);
        Assert.True(reviewed.IsSuccess, reviewed.Error?.Message);
        Assert.True(published.IsSuccess, published.Error?.Message);
        Assert.True(revised.IsSuccess, revised.Error?.Message);
        Assert.Equal("published", priorVersion.Status);
        Assert.Equal(RbacIds.Member(Uuid.Empty, AuthorId), priorVersion.AuthoredByMemberId);
        Assert.Equal(RbacIds.Member(Uuid.Empty, ApproverId), priorVersion.ApprovedByMemberId);
        Assert.Equal("initial", priorVersion.Content.Records.Single().Summary);
        Assert.Equal(2, view!.Versions.Count);
        Assert.Equal("draft", view.Versions[^1].Status);
        Assert.Equal("successor", view.Versions[^1].Content.Records.Single().Summary);
        Assert.Equal("initial", view.Versions[0].Content.Records.Single().Summary);
    }

    [Fact]
    public async Task ShouldReplayVersionReviewsAndApprovalGivenRetainedTemplateEvents()
    {
        // Arrange
        await using var template = new MethodologyTemplateScenario(Now);
        Assert.True((await template.CreateAsync(new CreateMethodologyTemplate(TemplateId, Content("first"),
            "Initial version."), AuthorId)).IsSuccess);
        template.Clock.Now = Now.AddMinutes(1);
        Assert.True((await template.ReviewAsync(new ReviewMethodologyTemplate(Uuid.CreateVersion4(), TemplateId,
            1, "approved", "Reviewed."), ReviewerId)).IsSuccess);
        template.Clock.Now = Now.AddMinutes(2);
        Assert.True((await template.PublishAsync(new ApproveMethodologyTemplateVersion(Uuid.CreateVersion4(),
            TemplateId, 1, "Approved."), ApproverId)).IsSuccess);
        var events = await template.FactsAsync(TemplateId);
        var original = await template.Views.ReadAsync(TemplateId, TestContext.Current.CancellationToken);

        // Act
        var replay = new AggregateScenario<MethodologyTemplate>(new MethodologyTemplate(TemplateId))
            .Given(events.ToArray()).Aggregate;
        var replayView = await template.Views.ReadAsync(replay, CancellationToken.None);

        // Assert
        Assert.Equal(original!.ContentSha256, replayView!.ContentSha256);
        Assert.Equal("published", replay.VersionStatus);
        Assert.Equal("published", replayView.Versions.Single().Status);
        Assert.Equal(RbacIds.Member(Uuid.Empty, ReviewerId), replayView.Versions.Single().Review!.ReviewedByMemberId);
    }

    internal static MethodologyTemplateContent Content(string summary) => MethodologyTemplateTestData.Content(summary);
}
