using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Applications.Commands;
using Badger.Features.Applications.Events;
using Badger.Features.Applications.Handlers;
namespace Badger.Tests.Features.Applications.Tests;

public sealed class ApplicationImportExecutionPreparationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldReplayUnitOrRequestedCancellationGivenAuthorizationWinsBeforeLosingPlanReadFailure(bool cancel)
    {
        // Arrange
        await using var host = new ApplicationImportHost();
        var (batch, process, _) = await ApplicationImportReceiverPreparationTests.SealedAsync(host);
        var claim = (await host.StepAsync(process, "claim", nameof(ClaimApplicationImportSource), process.Targets[0]))!;
        var claimed = await host.SendAsync(claim);
        Assert.True(claimed.IsSuccess, claimed.Error?.Message);
        var command = new ExecuteApplicationImport(ApplicationImportExecutionProcess.ExecuteCommandId(process), host.TenantId, batch.Id);
        var context = ApplicationImportReceiverPreparationTests.Context(command);
        var healthy = Handler(host, host.Content);
        using var cancellation = new CancellationTokenSource();
        var winner = Result.Failure(new RequestError(RequestErrorKind.Conflict, "No winner yet."));
        var fault = new ApplicationImportReceiverPreparationTests.FaultStore(host.Content, async () =>
        {
            winner = await healthy.HandleAsync(context, CancellationToken.None);
            Assert.True(winner.IsSuccess, winner.Error?.Message);
            if (cancel)
                cancellation.Cancel();
        });
        var result = Result.Failure(new RequestError(RequestErrorKind.Conflict, "Not executed yet."));

        // Act
        var failure = await Record.ExceptionAsync(async () => result = await Handler(host, fault)
            .HandleAsync(context, cancellation.Token));
        var authorizations = await host.EventsAsync<ApplicationImportExecutionAuthorized>(batch.Stream);

        // Assert
        Assert.True(winner.IsSuccess);
        Assert.Single(authorizations);
        Assert.Equal(command.CommandId, authorizations[0].Operation.LogicalId);
        if (cancel)
            Assert.Equal(cancellation.Token, Assert.IsAssignableFrom<OperationCanceledException>(failure).CancellationToken);
        else
        {
            Assert.Null(failure);
            Assert.True(result.IsSuccess, result.Error?.Message);
        }
        Assert.Equal(1, fault.Reads);
    }

    [Fact]
    public async Task ShouldReplayAuthorizedUnitWithoutPlanBodyGivenCurrentSourceClaimAndTenant()
    {
        // Arrange
        await using var host = new ApplicationImportHost();
        var (batch, process, _) = await ApplicationImportReceiverPreparationTests.SealedAsync(host);
        var claim = (await host.StepAsync(process, "claim", nameof(ClaimApplicationImportSource), process.Targets[0]))!;
        var claimed = await host.SendAsync(claim);
        Assert.True(claimed.IsSuccess, claimed.Error?.Message);
        var command = new ExecuteApplicationImport(ApplicationImportExecutionProcess.ExecuteCommandId(process), host.TenantId, batch.Id);
        var first = await Handler(host, host.Content).HandleAsync(ApplicationImportReceiverPreparationTests.Context(command), CancellationToken.None);
        Assert.True(first.IsSuccess, first.Error?.Message);
        var fault = new ApplicationImportReceiverPreparationTests.FaultStore(host.Content, null);

        // Act
        var replay = await Handler(host, fault).HandleAsync(ApplicationImportReceiverPreparationTests.Context(command), CancellationToken.None);

        // Assert
        Assert.True(replay.IsSuccess, replay.Error?.Message);
        Assert.Equal(0, fault.Reads);
        Assert.Single(await host.EventsAsync<ApplicationImportExecutionAuthorized>(batch.Stream));
    }

    [Fact]
    public async Task ShouldKeepRefusalTransienceGivenExecutionAuthorizationIsRefused()
    {
        // Arrange: the source is not claimed yet, so the authorization is refused for now.
        await using var host = new ApplicationImportHost();
        var (batch, process, applicationId) = await ApplicationImportReceiverPreparationTests.SealedAsync(host);
        var target = Assert.Single(process.Targets, key => key.EndsWith(applicationId.ToString(), StringComparison.Ordinal));

        // Act
        var failure = await Record.ExceptionAsync(() => host.StepAsync(process,
            ApplicationImportExecutionProcess.Reserve, nameof(ReserveApplicationImportTarget), target));

        // Assert
        Assert.True(Assert.IsType<ProcessStepRefusedException>(failure).Error.IsTransient);
        Assert.Empty(await host.EventsAsync<ApplicationImportExecutionAuthorized>(batch.Stream));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldKeepContentFailureKindGivenFrozenPlanCannotBeRead(bool unavailable)
    {
        // Arrange
        await using var host = new ApplicationImportHost();
        var (_, process, _) = await ApplicationImportReceiverPreparationTests.SealedAsync(host);
        var expected = unavailable
            ? new ImmutableContentUnavailableException("The plan is unavailable.")
            : new ImmutableContentIntegrityException("The plan is corrupt.");
        var services = new ContentOverride(host.Services, new ApplicationImportReceiverPreparationTests.FaultStore(
            host.Content, () => throw expected));
        var step = new ProcessStep(process, ApplicationImportExecutionProcess.Claim,
            nameof(ClaimApplicationImportSource), process.Targets[0], Uuid.CreateVersion4());

        // Act
        var failure = await Record.ExceptionAsync(async () => await host.Definition.CreateReceiver(step, services,
            TestContext.Current.CancellationToken));

        // Assert
        Assert.Same(expected, failure);
    }

    sealed class ContentOverride(IServiceProvider inner, IImmutableContentStore content) : IServiceProvider
    {
        public object? GetService(Type serviceType) =>
            serviceType == typeof(IImmutableContentStore) ? content : inner.GetService(serviceType);
    }

    static ExecuteApplicationImportHandler Handler(ApplicationImportHost host, IImmutableContentStore content) =>
        new(host.Reader, host.Services.GetRequiredService<IAggregateExecutor>(),
            new ApplicationImportVerifier(host.Reader, content), host.Activity, host.Clock);
}
