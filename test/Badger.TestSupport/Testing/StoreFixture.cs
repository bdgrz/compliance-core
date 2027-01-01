using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Badger.Tests.Testing;

/// <summary>Provides an in-memory Portia event store and aggregate repository for focused owner tests.</summary>
public sealed class StoreFixture : IAsyncDisposable
{
    public StoreFixture(IEventStore? store = null)
    {
        Store = store ?? new InMemoryEventStore();
        Application = new ApplicationFixture(builder =>
        {
            builder.Services.RemoveAll<IEventStore>();
            builder.Services.AddSingleton(Store);
        });
        var services = Application.Services;
        Repository = new RepositoryAdapter(services.GetRequiredService<IAggregateReader>(),
            services.GetRequiredService<IAggregateWriter>(), services.GetRequiredService<IAggregateExecutor>());
    }

    public IEventStore Store { get; }

    public ApplicationFixture Application { get; }

    public RepositoryAdapter Repository { get; }

    public IAggregateReader Reader => Repository;

    public IAggregateWriter Writer => Repository;

    public ValueTask DisposeAsync() => Application.DisposeAsync();

    public sealed class RepositoryAdapter(IAggregateReader reader, IAggregateWriter writer,
        IAggregateExecutor executor) : IAggregateReader, IAggregateWriter, IAggregateExecutor
    {
        public ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate,
            CancellationToken ct = default) where TAggregate : Aggregate => reader.HydrateAsync(aggregate, ct);

        public ValueTask SaveAsync<TAggregate>(TAggregate aggregate, IExecutionContext context,
            CancellationToken ct = default) where TAggregate : Aggregate => writer.SaveAsync(aggregate, context, ct);

        public ValueTask<Result> ExecuteAsync<TAggregate>(TAggregate aggregate,
            Func<TAggregate, AggregateOutcome> operation, IExecutionContext context,
            CancellationToken ct = default) where TAggregate : Aggregate =>
            executor.ExecuteAsync(aggregate, operation, context, ct);

        public ValueTask<Result<TOut>> ExecuteAsync<TAggregate, TOut>(TAggregate aggregate,
            Func<TAggregate, AggregateOutcome<TOut>> operation, IExecutionContext context,
            CancellationToken ct = default) where TAggregate : Aggregate =>
            executor.ExecuteAsync(aggregate, operation, context, ct);
    }
}
