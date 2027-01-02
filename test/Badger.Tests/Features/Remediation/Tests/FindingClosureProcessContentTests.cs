using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Proofs.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Tests.Testing;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Commands;
using Badger.Features.Remediation.Processes;
namespace Badger.Tests.Features.Remediation.Tests;

/// <summary>A process keeps waiting for content that is not visible yet and never retries content that is wrong.</summary>
public sealed class FindingClosureProcessContentTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldRetryOnlyUnavailableContentGivenClosureReceiver(bool unavailable)
    {
        // Arrange
        await using var services = Services(unavailable);
        var stream = new FindingAggregate(Uuid.CreateVersion4(), Uuid.CreateVersion4(), Uuid.CreateVersion4()).Stream;
        var step = new ProcessStep(Record(FindingClosureEffects.ProcessName, stream, []), FindingClosureProcess.Complete,
            nameof(CompleteFindingClosure), null, Uuid.CreateVersion4());

        // Act
        var failure = await Xunit.Record.ExceptionAsync(async () => await FindingClosureProcess.Definition()
            .CreateReceiver(step, services, TestContext.Current.CancellationToken));

        // Assert
        if (unavailable)
            Assert.IsType<SourceFactUnavailableException>(failure);
        else
            Assert.IsType<ImmutableContentIntegrityException>(failure);
    }

    static ProcessRecord Record(string process, EventStreamAddress stream, IEnumerable<string> targets)
    {
        var source = new NativeFactReference(stream, Uuid.CreateVersion4(), 1);
        return ProcessRecord.Start(ProcessKey.ForRoot(process, Uuid.CreateVersion4(), source), source, "1",
            NativeFacts.Ref(), targets, DateTimeOffset.UtcNow);
    }

    static ServiceProvider Services(bool unavailable) => new ServiceCollection()
        .AddSingleton<IImmutableContentStore>(new UnreadableContent(unavailable))
        .AddSingleton<IAggregateReader>(new UnusedReader())
        .BuildServiceProvider();

    sealed class UnusedReader : IAggregateReader
    {
        public ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate, CancellationToken ct = default)
            where TAggregate : Aggregate => throw new InvalidOperationException("Unreadable content selects no aggregate.");
    }

    sealed class UnreadableContent(bool unavailable) : IImmutableContentStore
    {
        public Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid contentId, string schema, string mediaType,
            ReadOnlyMemory<byte> bytes, CancellationToken ct = default) =>
            throw new InvalidOperationException("A receiver factory writes nothing before it read its intent.");

        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference,
            CancellationToken ct = default) => Task.FromException<ReadOnlyMemory<byte>>(unavailable
                ? new ImmutableContentUnavailableException("The content is not visible yet.")
                : new ImmutableContentIntegrityException("The content has another digest."));
    }
}
