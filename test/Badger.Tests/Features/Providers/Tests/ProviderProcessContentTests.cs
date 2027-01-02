using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Proofs.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Tests.Testing;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Commands;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Processes;
namespace Badger.Tests.Features.Providers.Tests;

/// <summary>A process keeps waiting for content that is not visible yet and never retries content that is wrong.</summary>
public sealed class ProviderProcessContentTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldRetryOnlyUnavailableContentGivenReviewReceiver(bool unavailable)
    {
        // Arrange
        await using var services = Services(unavailable);
        var stream = ProviderAssuranceStreams.Review(Uuid.CreateVersion4(), Uuid.CreateVersion4());
        var step = new ProcessStep(Record(ProviderReviewEffects.ProcessName, stream, []), "acquire",
            nameof(AuthorizeProviderAssuranceReportProviderReviewUse), null, Uuid.CreateVersion4());

        // Act
        var failure = await Xunit.Record.ExceptionAsync(async () => await ProviderReviewProcess.Definition()
            .CreateReceiver(step, services, TestContext.Current.CancellationToken));

        // Assert
        if (unavailable)
            Assert.IsType<SourceFactUnavailableException>(failure);
        else
            Assert.IsType<ImmutableContentIntegrityException>(failure);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldRetryOnlyUnavailableContentGivenRiskAcceptanceLinkReceiver(bool unavailable)
    {
        // Arrange
        await using var services = Services(unavailable);
        var stream = ProviderAssuranceStreams.Gap(Uuid.CreateVersion4(), Uuid.CreateVersion4(), Uuid.CreateVersion4());
        var step = new ProcessStep(Record(IndependentChildMaterializationProcess.Name, stream, []), "materialize",
            nameof(MaterializeProviderRiskAcceptanceLink), null, Uuid.CreateVersion4());

        // Act
        var failure = await Xunit.Record.ExceptionAsync(async () => await new ProviderRiskAcceptanceLinkMaterializer()
            .CreateAsync(step, services, TestContext.Current.CancellationToken));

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
