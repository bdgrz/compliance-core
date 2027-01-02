using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.Content.Contracts;
using Badger.Features.Remediation.Commands;
using Badger.Features.Remediation.Events;
using Badger.Features.Remediation.Reactors;
using Badger.Features.SourceFacts.Contracts;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Testing;
namespace Badger.Tests.Features.Remediation.Tests;

public sealed class CorrectiveActionOutcomeReactorTests
{
    [Theory]
    [InlineData("completed")]
    [InlineData("cancelled")]
    public async Task ShouldRepeatStableReportGivenSameCommittedTerminalSource(string outcome)
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await using var provider = fixture.Provider;
        var (finding, source) = await FindingCorrectiveActionOutcomeWorkflowTests.TerminalAsync(fixture, outcome);
        var scenario = new ReactorScenario(new TenantId(fixture.TenantId.ToString()));
        await using var scope = provider.CreateAsyncScope();
        var reactor = new CorrectiveActionOutcomeReactor(TypedReactionBus.For(scenario),
            scope.ServiceProvider.GetRequiredService<ISourceFactResolver>(), fixture.Content);
        await scenario.RunAsync(reactor, TestContext.Current.CancellationToken);

        // Act
        var first = outcome == "completed"
            ? await reactor.HandleAsync(AdministratorTransitionHost.ReactionOf<CorrectiveActionCompletedV2>(source), CancellationToken.None)
            : await reactor.HandleAsync(AdministratorTransitionHost.ReactionOf<CorrectiveActionCancelled>(source), CancellationToken.None);
        var second = outcome == "completed"
            ? await reactor.HandleAsync(AdministratorTransitionHost.ReactionOf<CorrectiveActionCompletedV2>(source), CancellationToken.None)
            : await reactor.HandleAsync(AdministratorTransitionHost.ReactionOf<CorrectiveActionCancelled>(source), CancellationToken.None);

        // Assert
        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.Equal(2, TypedReactionBus.Sent(scenario).Count);
        var expected = FindingCorrectiveActionOutcomeWorkflowTests.Report(fixture, finding, source, outcome);
        Assert.All(TypedReactionBus.Sent(scenario), request => Assert.Equal(expected, Assert.IsType<RecordCorrectiveActionOutcome>(request)));
    }

    [Fact]
    public async Task ShouldReturnRefusalGivenOutcomeReceiverRefusesReport()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await using var provider = fixture.Provider;
        var (_, source) = await FindingCorrectiveActionOutcomeWorkflowTests.TerminalAsync(fixture, "completed");
        var error = new RequestError(RequestErrorKind.Conflict, "Finding append was refused.", true);
        var scenario = new ReactorScenario(new TenantId(fixture.TenantId.ToString()));
        TypedReactionBus.FailWith<RecordCorrectiveActionOutcome>(scenario, error);
        await using var scope = provider.CreateAsyncScope();
        var reactor = new CorrectiveActionOutcomeReactor(TypedReactionBus.For(scenario),
            scope.ServiceProvider.GetRequiredService<ISourceFactResolver>(), fixture.Content);
        await scenario.RunAsync(reactor, TestContext.Current.CancellationToken);

        // Act
        var result = await reactor.HandleAsync(AdministratorTransitionHost.ReactionOf<CorrectiveActionCompletedV2>(source),
            CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(error, result.Error);
        Assert.Single(TypedReactionBus.Sent(scenario));
    }
}
