using System.Runtime.CompilerServices;
using Badger;
using Badger.Features.Content.Services;
using Badger.Features.MethodologyTemplates.Aggregates;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.MethodologyTemplates.History;
using Badger.Features.MethodologyTemplates.Models;
using Badger.Features.MethodologyTemplates.Readers;
using Badger.Features.NativeOperations.Models;
using Badger.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Badger.Tests.Features.MethodologyTemplates.Tests;

public sealed class TemplateVersionApplicationHistoryBoundaryTests
{
    [Fact]
    public async Task ShouldStopExecutorBeforeCommandGivenMalformedHistoryInProductionComposition()
    {
        // Arrange
        var events = new InMemoryEventStore();
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var template = Uuid.CreateVersion4();
        var application = Uuid.CreateVersion4();
        var owner = new TemplateVersionApplication(tenant, program, template, 1);
        var opened = DomainEventSeed.Attach(new TemplateVersionApplicationOpened(tenant, program, template, 1,
            application, ["control"], Uuid.CreateVersion4()), owner.Id, 1);
        var completed = DomainEventSeed.Attach(new TemplateVersionApplicationCompleted(tenant, program, template, 1,
            application, new TemplateApplicationOutcomeCounts(1, 0, 0), opened.ApplicationCommandId), owner.Id, 2);
        await events.AppendAsync(owner.Stream, 0, [opened, completed], TestContext.Current.CancellationToken);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Fitz:Endpoint"] = "ws://127.0.0.1:4090/ws",
            ["Fitz:ApplicationName"] = "template-history-tests",
            ["Cassie:ConnectionString"] = "Host=127.0.0.1;Port=55432;Database=postgres;Username=root;Password=unused;SSL Mode=Disable;Timeout=15",
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<IEventStore>(events);
        services.AddSingleton<IDomainEventReader>(events);
        services.AddSingleton<IKvClient>(new InMemoryKvClient());
        services.AddCompliance(configuration, developerAuthentication: true);
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await using var scope = provider.CreateAsyncScope();
        var executor = scope.ServiceProvider.GetRequiredService<IAggregateExecutor>();
        var invoked = false;

        // Act
        var failure = await Record.ExceptionAsync(async () => _ = await executor.ExecuteAsync(
            new TemplateVersionApplication(tenant, program, template, 1), current =>
            {
                invoked = true;
                return AggregateOutcome.CommitOnSuccess(current.Record(
                    new TemplateEntryOutcome("control", "refused", null, "destination_conflict")));
            }, new RequestDispatchContext(RequestActor.System), CancellationToken.None));

        // Assert
        Assert.IsType<ImmutableContentIntegrityException>(failure);
        Assert.False(invoked);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldNotReadBeyondCapturedPrefixGivenEmptyOrOpenedOwner(bool opened)
    {
        // Arrange
        await using var scenario = new MethodologyTemplateScenario(DateTimeOffset.UnixEpoch);
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var template = Uuid.CreateVersion4();
        var owner = new TemplateVersionApplication(tenant, program, template, 1);
        if (opened)
        {
            var fact = DomainEventSeed.Attach(new TemplateVersionApplicationOpened(tenant, program, template, 1,
                Uuid.CreateVersion4(), ["control"], Uuid.CreateVersion4()), owner.Id, 1);
            await scenario.Events.AppendAsync(owner.Stream, 0, [fact], TestContext.Current.CancellationToken);
        }
        var captured = await scenario.Reader.HydrateAsync(owner, TestContext.Current.CancellationToken);
        var events = new FailOnOverreadReader(scenario.Events, captured.CommittedStreamPosition);

        // Act
        var failure = await Record.ExceptionAsync(async () =>
            _ = await TemplateVersionApplicationHistory.ReadAsync(events, captured, TestContext.Current.CancellationToken));

        // Assert
        Assert.Null(failure);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRejectIncompleteAtomicTerminalAppendGivenPersistedChildHistory(bool finalOutcome)
    {
        // Arrange
        await using var scenario = new MethodologyTemplateScenario(DateTimeOffset.UnixEpoch);
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var template = Uuid.CreateVersion4();
        var application = Uuid.CreateVersion4();
        var owner = new TemplateVersionApplication(tenant, program, template, 1);
        var opened = DomainEventSeed.Attach(new TemplateVersionApplicationOpened(tenant, program, template, 1,
            application, finalOutcome ? ["control"] : [], Uuid.CreateVersion4()), owner.Id, 1);
        DomainEvent[] facts = finalOutcome
            ? [opened, DomainEventSeed.Attach(new TemplateEntryOutcomeRecorded(tenant, program, template, 1,
                application, new TemplateEntryOutcome("control", "refused", null, "destination_conflict")), owner.Id, 2)]
            : [opened];
        await scenario.Events.AppendAsync(owner.Stream, 0, facts, TestContext.Current.CancellationToken);
        var reader = new TemplateVersionApplicationAggregateReader(scenario.Reader, scenario.Events);

        // Act
        var failure = await Record.ExceptionAsync(async () => _ = await reader.HydrateAsync(new TemplateVersionApplication(tenant, program, template, 1), TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<ImmutableContentIntegrityException>(failure);
    }

    [Fact]
    public async Task ShouldRejectProposedOutcomeGivenNoPreparedProposalBase()
    {
        // Arrange
        await using var scenario = new MethodologyTemplateScenario(DateTimeOffset.UnixEpoch);
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var template = Uuid.CreateVersion4();
        var application = Uuid.CreateVersion4();
        var owner = new TemplateVersionApplication(tenant, program, template, 1);
        var recordId = Uuid.CreateVersion4();
        var source = new NativeFactReference(new EventStreamAddress(tenant.ToString(), "controls", recordId.ToString()),
            Uuid.CreateVersion4(), 1);
        var opened = DomainEventSeed.Attach(new TemplateVersionApplicationOpened(tenant, program, template, 1,
            application, ["control"], Uuid.CreateVersion4()), owner.Id, 1);
        var outcome = DomainEventSeed.Attach(new TemplateEntryOutcomeRecorded(tenant, program, template, 1,
            application, new TemplateEntryOutcome("control", "proposed", recordId, null, source)), owner.Id, 2);
        var completed = DomainEventSeed.Attach(new TemplateVersionApplicationCompleted(tenant, program, template, 1,
            application, new TemplateApplicationOutcomeCounts(0, 1, 0), opened.ApplicationCommandId), owner.Id, 3);
        await scenario.Events.AppendAsync(owner.Stream, 0, [opened, outcome, completed], TestContext.Current.CancellationToken);
        var captured = await scenario.Reader.HydrateAsync(owner, TestContext.Current.CancellationToken);

        // Act
        var failure = await Record.ExceptionAsync(async () =>
            _ = await TemplateVersionApplicationHistory.ReadAsync(scenario.Events, captured, TestContext.Current.CancellationToken));

        // Assert
        var error = Assert.IsType<ImmutableContentIntegrityException>(failure);
        Assert.Contains("proposal", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    sealed class FailOnOverreadReader(IDomainEventReader inner, ulong through) : IDomainEventReader
    {
        public IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamAddress stream, ulong fromOffset,
            CancellationToken ct = default) => ReadPrefixAsync(stream, fromOffset, ct);

        public IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamPattern pattern, EventCursor cursor,
            CancellationToken ct = default) => inner.ReadAsync(pattern, cursor, ct);

        async IAsyncEnumerable<DomainEventRecord> ReadPrefixAsync(EventStreamAddress stream, ulong fromOffset,
            [EnumeratorCancellation] CancellationToken ct)
        {
            if (through == 0)
                throw new InvalidOperationException("The empty captured cut must not be read.");
            ulong observed = 0;
            await foreach (var record in inner.ReadAsync(stream, fromOffset, ct).ConfigureAwait(false))
            {
                observed++;
                yield return record;
                if (observed == through)
                    throw new InvalidOperationException("The captured cut was overread.");
            }
        }
    }
}
