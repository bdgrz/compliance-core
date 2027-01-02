using System.Security.Claims;
using Badger.Features.Processes.Aggregates;
using Badger.Features.Processes.Commands;
using Badger.Features.Processes.Events;
using Badger.Features.Processes.Handlers;
using Badger.Features.Processes.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Processes.Queries;
using Badger.Features.Processes.Reactors;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Badger.Tests.Features.Processes.Tests;

public sealed class ProcessQuarantineTests
{
    static readonly Uuid Operator = Uuid.CreateVersion4();

    [Fact]
    public async Task ShouldQuarantineGivenTransientFailuresReachAttemptLimit()
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync(new ProcessDriverOptions { TransientAttemptLimit = 2 });
        scenario.FailTransiently("ApplyA");

        // Act
        var waiting = await scenario.Host.RunAsync();
        var quarantined = await scenario.Host.RunAsync();

        // Assert
        Assert.Equal(ProcessState.Pending, waiting.State);
        Assert.Null(waiting.Quarantine);
        Assert.Equal(ProcessState.Quarantined, quarantined.State);
        Assert.Equal(2, quarantined.Attempts);
        Assert.Equal(new ProcessQuarantineEntry(scenario.Host.Clock.GetUtcNow(), false), quarantined.Quarantine);
        Assert.Contains("target busy", quarantined.Note, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ShouldListQuarantinedProcessesInPagesGivenOneKindHasMore()
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        scenario.FailPermanently("ApplyA");
        var quarantined = await scenario.Host.RunAsync();
        var otherKey = ProcessTestHost.Key with { SourceId = Uuid.CreateVersion4() };
        await scenario.Host.Store.CreateIfAbsentAsync(quarantined with { Key = otherKey }, TestContext.Current.CancellationToken);
        var runningKey = ProcessTestHost.Key with { SourceId = Uuid.CreateVersion4() };
        await scenario.Host.Store.CreateIfAbsentAsync(ProcessRecord.Start(runningKey, ProcessTestHost.Source, "initial",
            ProcessTestHost.Intent, [], scenario.Host.Clock.GetUtcNow()), TestContext.Current.CancellationToken);

        // Act
        var first = await scenario.ListAsync(new ListQuarantinedProcesses(Limit: 1));
        var second = await scenario.ListAsync(new ListQuarantinedProcesses(Limit: 1, Cursor: first.Value!.NextCursor));
        var end = await scenario.ListAsync(new ListQuarantinedProcesses(Limit: 1, Cursor: second.Value!.NextCursor));
        var malformed = await scenario.ListAsync(new ListQuarantinedProcesses(Cursor: ProcessTestHost.Process + "|nonsense"));

        // Assert
        Assert.Equal(new[] { ProcessTestHost.Key.SourceId, otherKey.SourceId }.OrderBy(static id => id.ToString(), StringComparer.Ordinal),
            first.Value.Items.Concat(second.Value.Items).Select(static item => item.SourceId)
                .OrderBy(static id => id.ToString(), StringComparer.Ordinal));
        Assert.Empty(end.Value!.Items);
        Assert.Null(end.Value.NextCursor);
        Assert.Equal(RequestErrorKind.Validation, malformed.Error?.Kind);
    }

    [Fact]
    public async Task ShouldCompleteFromFailedStepGivenOperatorResumes()
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        scenario.FailPermanently("ApplyA");
        var quarantined = await scenario.Host.RunAsync();
        scenario.Succeed("ApplyA");
        var request = Scenario.Request(quarantined.Version, ProcessQuarantineResolutions.Resume);

        // Act
        var resolved = await scenario.ResolveAsync(request);
        await scenario.ReactAsync();
        var released = await scenario.Host.Store.ReadAsync(ProcessTestHost.Key, TestContext.Current.CancellationToken);
        var due = await scenario.Host.Store.ScanPendingAsync(ProcessTestHost.Process, scenario.Host.Clock.GetUtcNow(), 10,
            TestContext.Current.CancellationToken);
        var completed = await scenario.Host.RunAsync();

        // Assert
        Assert.True(resolved.IsSuccess, resolved.Error?.Message);
        Assert.Equal(ProcessState.Pending, released!.State);
        Assert.Equal(0, released.Attempts);
        Assert.Equal([ProcessTestHost.Key], due);
        Assert.Equal(ProcessState.Completed, completed.State);
        Assert.Empty((await scenario.ListAsync(new ListQuarantinedProcesses())).Value!.Items);
        var fact = Assert.IsType<ProcessQuarantineResolved>(Assert.Single(await scenario.FactsAsync()));
        Assert.Equal(Operator.ToString(), fact.ResolvedBy.Id);
        Assert.Equal("The target was repaired.", fact.Reason);
    }

    [Fact]
    public async Task ShouldReleaseWhatWasHeldGivenOperatorAborts()
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        scenario.FailPermanently("ApplyA");
        var quarantined = await scenario.Host.RunAsync();

        // Act
        var resolved = await scenario.ResolveAsync(Scenario.Request(quarantined.Version, ProcessQuarantineResolutions.Abort));
        await scenario.ReactAsync();
        var aborted = await scenario.Host.RunAsync();

        // Assert
        Assert.True(resolved.IsSuccess, resolved.Error?.Message);
        Assert.Equal(ProcessState.Aborted, aborted.State);
        Assert.Equal(["AcquireX", "ApplyA", "RejectX", "SettleX"],
            scenario.Host.Recorder.Calls.Select(static call => call.Receiver).ToArray());
    }

    [Fact]
    public async Task ShouldContinueAbortGivenResumeOfQuarantineReachedWhileAborting()
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        scenario.Reject("ApplyA");
        scenario.FailPermanently("SettleX");
        var quarantined = await scenario.Host.RunAsync();
        scenario.Succeed("SettleX");

        // Act
        await scenario.ResolveAsync(Scenario.Request(quarantined.Version, ProcessQuarantineResolutions.Resume));
        await scenario.ReactAsync();
        var aborted = await scenario.Host.RunAsync();

        // Assert
        Assert.Equal(ProcessState.Quarantined, quarantined.State);
        Assert.True(quarantined.Quarantine?.WhileAborting);
        Assert.Equal(ProcessState.Aborted, aborted.State);
        Assert.Equal(["AcquireX", "ApplyA", "RejectX", "SettleX", "SettleX"],
            scenario.Host.Recorder.Calls.Select(static call => call.Receiver).ToArray());
    }

    [Theory]
    [InlineData(true, ProcessState.Pending)]
    [InlineData(false, ProcessState.Quarantined)]
    public async Task ShouldKeepTransienceGivenReceiverDependencyRefused(bool transient, ProcessState expected)
    {
        // Arrange
        var definition = ProcessTestHost.Definition() with
        {
            CreateReceiver = (_, _, _) => throw new ProcessStepRefusedException(
                new RequestError(RequestErrorKind.Conflict, "dependency refused", transient)),
        };
        await using var host = new ProcessTestHost(definition: definition);
        await host.StartAsync("t1");

        // Act
        var record = await host.RunAsync();

        // Assert
        Assert.Equal(expected, record.State);
        Assert.Contains("dependency refused", record.Note, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ShouldAbortGivenCancellationOfQuarantinedProcess()
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        scenario.FailPermanently("ApplyA");
        await scenario.Host.RunAsync();
        await using var scope = scenario.Host.Provider.CreateAsyncScope();

        // Act
        await scope.ServiceProvider.GetRequiredService<ProcessDriver>().AbortAsync(ProcessTestHost.Key,
            TestContext.Current.CancellationToken);
        var record = await scenario.Host.RunAsync();

        // Assert
        Assert.Equal(ProcessState.Aborted, record.State);
        Assert.Equal(["AcquireX", "ApplyA", "RejectX", "SettleX"],
            scenario.Host.Recorder.Calls.Select(static call => call.Receiver).ToArray());
    }

    [Fact]
    public async Task ShouldConfirmRetryAndRefuseChangedIntentGivenQuarantineAlreadyResolved()
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        scenario.FailPermanently("ApplyA");
        var quarantined = await scenario.Host.RunAsync();
        scenario.Succeed("ApplyA");
        var request = Scenario.Request(quarantined.Version, ProcessQuarantineResolutions.Resume);
        await scenario.ResolveAsync(request);
        await scenario.ReactAsync();
        await scenario.Host.RunAsync();

        // Act
        var retry = await scenario.ResolveAsync(request);
        await scenario.ReactAsync();
        var changed = await scenario.ResolveAsync(request with { Resolution = ProcessQuarantineResolutions.Abort });
        var competing = await scenario.ResolveAsync(request with { ResolutionId = Uuid.CreateVersion4() });

        // Assert
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.Equal(RequestErrorKind.Conflict, changed.Error?.Kind);
        Assert.Equal(RequestErrorKind.Conflict, competing.Error?.Kind);
        Assert.Single(await scenario.FactsAsync());
        Assert.Equal(ProcessState.Completed, (await scenario.Host.Store.ReadAsync(ProcessTestHost.Key,
            TestContext.Current.CancellationToken))!.State);
    }

    [Theory]
    [InlineData(1, "resume", "The target was repaired.", RequestErrorKind.Conflict)]
    [InlineData(0, "resume", " ", RequestErrorKind.Validation)]
    [InlineData(0, "retry", "The target was repaired.", RequestErrorKind.Validation)]
    public async Task ShouldRefuseWithoutFactGivenInvalidOrStaleResolution(int versionOffset, string resolution,
        string reason, RequestErrorKind expected)
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        scenario.FailPermanently("ApplyA");
        var quarantined = await scenario.Host.RunAsync();
        var request = Scenario.Request(quarantined.Version + versionOffset, resolution) with { Reason = reason };

        // Act
        var result = await scenario.ResolveAsync(request);

        // Assert
        Assert.Equal(expected, result.Error?.Kind);
        Assert.Empty(await scenario.FactsAsync());
        Assert.Equal(quarantined, await scenario.Host.Store.ReadAsync(ProcessTestHost.Key, TestContext.Current.CancellationToken));
    }

    sealed class Scenario : IAsyncDisposable
    {
        readonly InMemoryEventStore _events = new();
        readonly ServiceProvider _provider;
        readonly AsyncServiceScope _scope;

        Scenario(ProcessDriverOptions? options)
        {
            Host = new ProcessTestHost(options: options);
            var services = new ServiceCollection();
            services.AddSingleton<IEventStore>(_events);
            services.AddPortia();
            _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            _scope = _provider.CreateAsyncScope();
        }

        public ProcessTestHost Host { get; }

        public static async Task<Scenario> CreateAsync(ProcessDriverOptions? options = null)
        {
            var scenario = new Scenario(options);
            await scenario.Host.StartAsync("t1");
            return scenario;
        }

        public static ResolveProcessQuarantine Request(long version, string resolution) => new(Uuid.CreateVersion4(),
            ProcessTestHost.Key.ProcessKind, ProcessTestHost.Key.Realm, ProcessTestHost.Key.RootOperationId,
            ProcessTestHost.Key.SourceId, version, resolution, "The target was repaired.");

        public void FailTransiently(string receiver) => Script(receiver,
            Result<ReceiverOutcome>.Failure(new RequestError(RequestErrorKind.Conflict, "target busy", true)));

        public void FailPermanently(string receiver) => Script(receiver,
            Result<ReceiverOutcome>.Failure(new RequestError(RequestErrorKind.Conflict, "different intent")));

        public void Reject(string receiver) => Script(receiver,
            Result<ReceiverOutcome>.Success(new ReceiverOutcome.Rejected("competing association")));

        public void Succeed(string receiver) => Script(receiver,
            Result<ReceiverOutcome>.Success(new ReceiverOutcome.Applied(ProcessTestHost.Source)));

        public ValueTask<Result> ResolveAsync(ResolveProcessQuarantine request) => new ResolveProcessQuarantineHandler(
            Host.Store, _scope.ServiceProvider.GetRequiredService<IAggregateExecutor>(), Host.Clock).HandleAsync(
            new RequestContext<ResolveProcessQuarantine>(request, Person()), TestContext.Current.CancellationToken);

        public ValueTask<Result<Page<QuarantinedProcessView>>> ListAsync(ListQuarantinedProcesses request) =>
            new ListQuarantinedProcessesHandler(Host.Quarantined, Host.Provider.GetRequiredService<ProcessCatalog>())
                .HandleAsync(new RequestContext<ListQuarantinedProcesses>(request, Person()),
                    TestContext.Current.CancellationToken);

        public async Task ReactAsync()
        {
            await using var scope = Host.Provider.CreateAsyncScope();
            var reactor = new ProcessQuarantineReactor(scope.ServiceProvider.GetRequiredService<ProcessDriver>());
            foreach (var fact in await FactsAsync())
                Assert.True((await reactor.HandleAsync(new Context((ProcessQuarantineResolved)fact),
                    TestContext.Current.CancellationToken)).IsSuccess);
        }

        public async Task<IReadOnlyList<DomainEvent>> FactsAsync()
        {
            var facts = new List<DomainEvent>();
            await foreach (var record in _events.ReadAsync(EventStreamPattern.ForPattern("bdgrz", ProcessQuarantine.Area),
                EventCursor.Start, TestContext.Current.CancellationToken))
                facts.Add(record.Event);
            return facts;
        }

        public async ValueTask DisposeAsync()
        {
            await _scope.DisposeAsync();
            await _provider.DisposeAsync();
            await Host.DisposeAsync();
        }

        static ClaimsPrincipal Person() => new(new ClaimsIdentity([new Claim("iss", "bdgrz"),
            new Claim("sub", Operator.ToString()), new Claim("email", "operator@example.test")], "UnitTest"));

        void Script(string receiver, Result<ReceiverOutcome> outcome) => Host.Recorder.Script(receiver, _ => outcome);
    }

    sealed class Context(ProcessQuarantineResolved trigger) : IReactorContext<ProcessQuarantineResolved>
    {
        public ProcessQuarantineResolved Trigger { get; } = trigger;
        public DomainEventRecord Source { get; } = new(new EventStreamAddress("bdgrz", ProcessQuarantine.Area, "probe"), trigger,
            0, EventCursor.Start);
        public ClaimsPrincipal Actor { get; } = RequestActor.System;
        public Uuid ExecutionId { get; } = Uuid.CreateVersion4();
        public Uuid CorrelationId { get; } = Uuid.CreateVersion4();
        public Uuid CauseId => Trigger.Metadata.EventId;
        public DateTimeOffset StartedAt => Trigger.ResolvedAt;
        public Uuid CreateEffectId(string effectName) => ReactorEffectIds.Create(Source, effectName);
    }
}
