using Badger.Features.AuditorRequests.Events;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Processes.Processes;
using Cntryl.Portia;
namespace Badger.Tests.Features.AuditorRequests.Tests;

public sealed class AuditorResponseSupersessionTests
{
    [Theory]
    [InlineData("rejected")]
    [InlineData("changes_requested")]
    public async Task ShouldResolveRequestGivenDeclinedResponseSupersededByAcceptedOne(string outcome)
    {
        // Arrange
        await using var fixture = new AuditorRequestFixture();
        var requestId = await fixture.SeedRequestAsync();
        var declined = Uuid.CreateVersion4();
        await DeliveredAsync(fixture, requestId, declined);
        Assert.True((await fixture.RecordDispositionAsync(requestId, declined, outcome)).IsSuccess);
        var blocked = await fixture.ResolveAsync(requestId);
        var answer = Uuid.CreateVersion4();
        await DeliveredAsync(fixture, requestId, answer, declined);
        Assert.True((await fixture.AcceptAsync(requestId, answer)).IsSuccess);

        // Act
        var (accepted, operationId) = await fixture.ResolveAsync(requestId);
        Assert.True(accepted.IsSuccess, accepted.Error?.Message);
        var process = await fixture.FinishResolutionAsync(operationId);
        var request = await fixture.RequestAsync(requestId);
        var view = (await fixture.Requests.ReadAsync(fixture.TenantId, fixture.ProgramId, requestId,
            TestContext.Current.CancellationToken)).View!;

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, blocked.Result.Error?.Kind);
        Assert.Equal(ProcessState.Completed, process.State);
        Assert.NotNull(request.Resolved);
        Assert.Equal(declined, view.Responses.Single(response => response.ResponseId == answer).SupersedesResponseId);
        Assert.Equal(outcome, view.Responses.Single(response => response.ResponseId == declined).Disposition?.Outcome);
    }

    [Fact]
    public async Task ShouldRefuseSupersessionWithNoFactGivenUnknownUndeliveredOrAcceptedResponse()
    {
        // Arrange
        await using var fixture = new AuditorRequestFixture();
        var requestId = await fixture.SeedRequestAsync();
        var draft = Uuid.CreateVersion4();
        Assert.True((await fixture.DraftAsync(requestId, draft)).IsSuccess);
        Assert.Equal(ProcessState.Completed, (await fixture.MaterializeAsync(draft)).State);
        var accepted = Uuid.CreateVersion4();
        await DeliveredAsync(fixture, requestId, accepted);
        Assert.True((await fixture.AcceptAsync(requestId, accepted)).IsSuccess);
        var before = await fixture.RequestAsync(requestId);

        // Act
        var unknown = await fixture.DraftAsync(requestId, Uuid.CreateVersion4(), supersedes: Uuid.CreateVersion4());
        var undelivered = await fixture.DraftAsync(requestId, Uuid.CreateVersion4(), supersedes: draft);
        var alreadyAccepted = await fixture.DraftAsync(requestId, Uuid.CreateVersion4(), supersedes: accepted);
        var after = await fixture.RequestAsync(requestId);

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, unknown.Error?.Kind);
        Assert.Equal(RequestErrorKind.Conflict, undelivered.Error?.Kind);
        Assert.Equal(RequestErrorKind.Conflict, alreadyAccepted.Error?.Kind);
        Assert.Equal(before.Revision, after.Revision);
    }

    [Fact]
    public async Task ShouldResolveRequestGivenAbandonedDraftDiscarded()
    {
        // Arrange
        await using var fixture = new AuditorRequestFixture();
        var requestId = await fixture.SeedRequestAsync();
        var abandoned = Uuid.CreateVersion4();
        Assert.True((await fixture.DraftAsync(requestId, abandoned)).IsSuccess);
        Assert.Equal(ProcessState.Completed, (await fixture.MaterializeAsync(abandoned)).State);
        var answer = Uuid.CreateVersion4();
        await DeliveredAsync(fixture, requestId, answer);
        Assert.True((await fixture.AcceptAsync(requestId, answer)).IsSuccess);

        // Act
        var discarded = await fixture.DiscardAsync(requestId, abandoned);
        var (accepted, operationId) = await fixture.ResolveAsync(requestId);
        Assert.True(accepted.IsSuccess, accepted.Error?.Message);
        var process = await fixture.FinishResolutionAsync(operationId);
        var view = (await fixture.Requests.ReadAsync(fixture.TenantId, fixture.ProgramId, requestId,
            TestContext.Current.CancellationToken)).View!;

        // Assert
        Assert.True(discarded.IsSuccess, discarded.Error?.Message);
        Assert.Equal(ProcessState.Completed, process.State);
        Assert.NotNull((await fixture.RequestAsync(requestId)).Resolved);
        var response = view.Responses.Single(item => item.ResponseId == abandoned);
        Assert.Equal("discarded", response.Status);
        Assert.Equal("The draft was abandoned.", response.Discard?.Reason);
    }

    [Fact]
    public async Task ShouldReplayDiscardAndRefuseLaterWritesGivenDiscardedDraft()
    {
        // Arrange
        await using var fixture = new AuditorRequestFixture();
        var requestId = await fixture.SeedRequestAsync();
        var responseId = Uuid.CreateVersion4();
        Assert.True((await fixture.DraftAsync(requestId, responseId)).IsSuccess);
        Assert.Equal(ProcessState.Completed, (await fixture.MaterializeAsync(responseId)).State);
        var expected = (await fixture.ResponseAsync(requestId, responseId)).Revision;
        var commandId = Uuid.CreateVersion4();
        Assert.True((await fixture.DiscardAsync(requestId, responseId, commandId, expected)).IsSuccess);
        var owner = await fixture.ResponseAsync(requestId, responseId);

        // Act
        var retry = await fixture.DiscardAsync(requestId, responseId, commandId, expected);
        var again = await fixture.DiscardAsync(requestId, responseId);
        var submitted = await fixture.SubmitAsync(requestId, responseId);
        var revised = owner.PrepareRevise(owner.Revision);
        var saved = await fixture.ResponseAsync(requestId, responseId);

        // Assert
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.Equal(RequestErrorKind.Conflict, again.Error?.Kind);
        Assert.Equal(RequestErrorKind.Conflict, submitted.Error?.Kind);
        Assert.Equal(RequestErrorKind.Conflict, revised.Error?.Kind);
        Assert.Equal(owner.Revision, saved.Revision);
        Assert.Single((await fixture.ResponseHistoryAsync(requestId, responseId)).OfType<AuditorResponseDiscarded>());
    }

    [Fact]
    public async Task ShouldRefuseDiscardWithNoFactGivenDeliveredResponse()
    {
        // Arrange
        await using var fixture = new AuditorRequestFixture();
        var requestId = await fixture.SeedRequestAsync();
        var responseId = Uuid.CreateVersion4();
        await DeliveredAsync(fixture, requestId, responseId);
        var before = await fixture.ResponseAsync(requestId, responseId);

        // Act
        var refused = await fixture.DiscardAsync(requestId, responseId);
        var after = await fixture.ResponseAsync(requestId, responseId);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, refused.Error?.Kind);
        Assert.Equal(before.Revision, after.Revision);
        Assert.Equal("delivered", after.Status);
    }

    [Fact]
    public async Task ShouldCancelResolutionAndReopenAdmissionGivenResponseThatCannotBeHeld()
    {
        // Arrange: both responses are admitted but not materialized, so the resolution is accepted before either is proven.
        await using var fixture = new AuditorRequestFixture();
        var requestId = await fixture.SeedRequestAsync();
        var responses = new[] { Uuid.CreateVersion4(), Uuid.CreateVersion4() }
            .OrderBy(id => AuditorRequestResolutionEffects.ResponseKey(fixture.TenantId, fixture.ProgramId, requestId, id),
                StringComparer.Ordinal).ToArray();
        foreach (var id in responses)
            Assert.True((await fixture.DraftAsync(requestId, id)).IsSuccess);
        var (accepted, operationId) = await fixture.ResolveAsync(requestId);
        Assert.True(accepted.IsSuccess, accepted.Error?.Message);
        Assert.Equal(ProcessState.Completed, (await fixture.MaterializeAsync(responses[0])).State);

        // Act
        var process = await fixture.FinishResolutionAsync(operationId);
        var request = await fixture.RequestAsync(requestId);
        var late = await fixture.MaterializeAsync(responses[1]);
        var discarded = await fixture.DiscardAsync(requestId, responses[0]);

        // Assert
        Assert.Equal(ProcessState.Aborted, process.State);
        Assert.True(request.IsOpen);
        Assert.Null(request.PendingResolution);
        Assert.Equal(ProcessState.Completed, late.State);
        Assert.True(discarded.IsSuccess, discarded.Error?.Message);
        foreach (var id in responses)
        {
            Assert.False((await fixture.ResponseAsync(requestId, id)).Uses.HasActiveUse);
            Assert.Single((await fixture.ResponseHistoryAsync(requestId, id))
                .OfType<AuditorResponseRequestResolutionUseSettled>());
        }
    }

    static async Task DeliveredAsync(AuditorRequestFixture fixture, Uuid requestId, Uuid responseId, Uuid? supersedes = null)
    {
        var drafted = await fixture.DraftAsync(requestId, responseId, supersedes: supersedes);
        Assert.True(drafted.IsSuccess, drafted.Error?.Message);
        Assert.Equal(ProcessState.Completed, (await fixture.MaterializeAsync(responseId)).State);
        Assert.True((await fixture.SubmitAsync(requestId, responseId)).IsSuccess);
        Assert.True((await fixture.ReviewAsync(requestId, responseId)).IsSuccess);
        Assert.True((await fixture.DeliverAsync(requestId, responseId)).IsSuccess);
    }
}
