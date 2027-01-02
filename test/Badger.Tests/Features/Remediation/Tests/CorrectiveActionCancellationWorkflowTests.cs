using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.Remediation.Commands;
using Badger.Features.Remediation.Models;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Testing;
namespace Badger.Tests.Features.Remediation.Tests;

public sealed class CorrectiveActionCancellationWorkflowTests
{
    [Fact]
    public async Task ShouldPreserveReasonAndExactRetryGivenLeadCancelsOpenAction()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await using var provider = fixture.Provider;
        var finding = await WithActionAsync(fixture);
        var request = Cancel(fixture, finding, "  Duplicate; other action removes access.  ");

        // Act
        var first = await fixture.AsAsync(fixture.LeadUserId, request);
        var retry = await fixture.AsAsync(fixture.LeadUserId, request);
        var read = await fixture.GetFindingAsync(finding.FindingId);

        // Assert
        var action = Assert.Single(read.CorrectiveActions);
        Assert.Equal("cancelled", action.Status);
        Assert.Equal("Duplicate; other action removes access.", action.CancellationReason);
        Assert.Equal(fixture.LeadMemberId, action.CancelledByMemberId);
        Assert.NotNull(action.CancelledAt);
        Assert.Null(action.CompletedAt);
        Assert.Null(action.Evidence);
        Assert.Equal(2, action.Revision);
        Assert.Equal(WireJson.Of(first), WireJson.Of(retry));
        Assert.Equal(WireJson.Of(first), WireJson.Of(read));
        Assert.Equal("corrective_action_cancelled", read.History[^1].Change);
    }

    [Fact]
    public async Task ShouldRefuseWithoutFactGivenActionOwnerHasNoCancellationPermission()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await using var provider = fixture.Provider;
        var finding = await WithActionAsync(fixture);

        // Act
        await fixture.Scenario(fixture.OwnerUserId).When(Cancel(fixture, finding, "No longer needed."), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Forbidden);
        var after = await fixture.GetFindingAsync(finding.FindingId);

        // Assert
        Assert.Equal("open", Assert.Single(after.CorrectiveActions).Status);
        Assert.Equal(finding.History.Count, after.History.Count);
    }

    [Fact]
    public async Task ShouldRejectChangedIntentGivenCancellationCommandRetried()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await using var provider = fixture.Provider;
        var finding = await WithActionAsync(fixture);
        var request = Cancel(fixture, finding, "Duplicate action.");
        await fixture.AsAsync(fixture.LeadUserId, request);

        // Act
        await fixture.Scenario(fixture.LeadUserId).When(request with { Reason = "Changed explanation." }, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);
        var after = await fixture.GetFindingAsync(finding.FindingId);

        // Assert
        Assert.Equal("Duplicate action.", Assert.Single(after.CorrectiveActions).CancellationReason);
        Assert.Single(after.History, entry => entry.Change == "corrective_action_cancelled");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ShouldRefuseWithoutHistoryGivenMissingCancellationReason(string reason)
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await using var provider = fixture.Provider;
        var finding = await WithActionAsync(fixture);

        // Act
        await fixture.Scenario(fixture.LeadUserId).When(Cancel(fixture, finding, reason), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Validation);
        var after = await fixture.GetFindingAsync(finding.FindingId);

        // Assert
        Assert.Equal("open", Assert.Single(after.CorrectiveActions).Status);
        Assert.Equal(finding.History.Count, after.History.Count);
    }

    [Fact]
    public async Task ShouldRefuseCompletionGivenCancelledAction()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await using var provider = fixture.Provider;
        var finding = await WithActionAsync(fixture);
        var cancelled = await fixture.AsAsync(fixture.LeadUserId, Cancel(fixture, finding, "Duplicate action."));
        var action = Assert.Single(cancelled.CorrectiveActions);

        // Act
        await fixture.Scenario(fixture.OwnerUserId).When(fixture.Complete(cancelled, action.ActionId,
                "Completed later.", OperationsFixture.FullSupport), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);

        // Assert
        Assert.Equal("cancelled", Assert.Single((await fixture.GetFindingAsync(finding.FindingId)).CorrectiveActions).Status);
    }

    [Fact]
    public async Task ShouldCloseFindingGivenEveryActionCancelledWithReasonAndIndependentCloser()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await using var provider = fixture.Provider;
        var finding = await WithActionAsync(fixture);
        var cancelled = await fixture.AsAsync(fixture.LeadUserId, Cancel(fixture, finding,
            "Duplicate; resolution evidence proves access was removed under the retained action."));

        // Act
        var closed = await fixture.CloseAsync(fixture.ApproverUserId, cancelled);

        // Assert
        Assert.Equal("closed", closed.Status);
        Assert.Equal("cancelled", Assert.Single(closed.CorrectiveActions).Status);
        Assert.NotNull(closed.Closure);
    }

    [Fact]
    public async Task ShouldCloseFindingGivenMixedCompletedAndCancelledActions()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await using var provider = fixture.Provider;
        var first = await WithActionAsync(fixture);
        var cancelled = await fixture.AsAsync(fixture.LeadUserId, Cancel(fixture, first, "Duplicate work."));
        var finding = await fixture.AddActionAsync(cancelled, fixture.OwnerMemberId, fixture.Today.AddDays(4),
            "Remove remaining access.");
        var open = Assert.Single(finding.CorrectiveActions, action => action.Status == "open");
        var resolved = await fixture.CompleteActionAsync(fixture.OwnerUserId, finding, open.ActionId);

        // Act
        var closed = await fixture.CloseAsync(fixture.ApproverUserId, resolved);

        // Assert
        Assert.Equal("closed", closed.Status);
        Assert.Single(closed.CorrectiveActions, action => action.Status == "completed");
        Assert.Single(closed.CorrectiveActions, action => action.Status == "cancelled");
    }

    [Fact]
    public async Task ShouldRefuseCancellationGivenActionBelongsToAnotherFinding()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await using var provider = fixture.Provider;
        var original = await WithActionAsync(fixture);
        var other = await fixture.RaiseFindingAsync(fixture.OwnerMemberId);
        var request = Cancel(fixture, original, "Duplicate action.") with { FindingId = other.FindingId };

        // Act
        await fixture.Scenario(fixture.LeadUserId).When(request, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.NotFound);
        var after = await fixture.GetFindingAsync(original.FindingId);

        // Assert
        Assert.Equal("open", Assert.Single(after.CorrectiveActions).Status);
        Assert.Equal(original.History.Count, after.History.Count);
    }

    [Fact]
    public async Task ShouldKeepFindingUnclosedGivenCancellationAuthorReviewsOwnClosureProposal()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await using var provider = fixture.Provider;
        var finding = await WithActionAsync(fixture);
        await fixture.AsAsync(fixture.LeadUserId, Cancel(fixture, finding, "Duplicate work."));
        var resolved = await fixture.ReportCorrectiveActionOutcomesAsync(finding.FindingId);
        var proposed = await fixture.ProposeClosureAsync(fixture.LeadUserId, resolved);
        Assert.True(proposed.IsSuccess, proposed.Error?.Message);

        // Act
        var review = await fixture.ReviewClosureAsync(fixture.LeadUserId, fixture.ReviewOf(proposed.Value));
        var result = await fixture.GetFindingAsync(finding.FindingId);
        var owner = await fixture.FindingStreamAsync(finding.FindingId);

        // Assert
        Assert.False(review.IsSuccess);
        Assert.Equal(RequestErrorKind.Forbidden, review.Error.Kind);
        Assert.Null(result.Closure);
        Assert.Null(owner.Closed);
        Assert.Null(owner.PendingClosure);
        Assert.Equal("cancelled", Assert.Single(result.CorrectiveActions).Status);
    }

    static async Task<FindingView> WithActionAsync(OperationsFixture fixture)
    {
        var finding = await fixture.RaiseFindingAsync(fixture.OwnerMemberId);
        return await fixture.AddActionAsync(finding, fixture.OwnerMemberId, fixture.Today.AddDays(4));
    }

    static CancelCorrectiveAction Cancel(OperationsFixture fixture, FindingView finding, string reason)
    {
        var action = Assert.Single(finding.CorrectiveActions);
        return new CancelCorrectiveAction(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
            finding.FindingId, action.Revision, action.ActionId, reason);
    }
}
