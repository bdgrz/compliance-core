using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Badger.Tests.Testing;

/// <summary>Runs a reactor over committed records with progress that outlives the run.</summary>
/// <remarks>
///     Use this instead of <see cref="ReactorScenario" /> to assert on checkpoints or to redeliver after a failure. The
///     scenario always substitutes its own checkpoint store, so progress observed outside it never changes.
/// </remarks>
public static class CheckpointedReactor
{
    /// <summary>Runs the reactor over a store; repeat with the same store and checkpoints to redeliver.</summary>
    public static async Task<ProjectionCheckpoint> RunAsync<TReactor>(TReactor reactor,
        IProjectionCheckpointStore checkpoints, TenantId tenant, string workloadName, EventStreamPattern pattern,
        IEventStore store, CancellationToken ct = default)
        where TReactor : class, IReactor
    {
        await using var application = new PortiaApplicationProvider(builder =>
        {
            builder.Services.AddSingleton(store);
            builder.Services.AddSingleton<IDomainEventReader>(store);
            builder.Services.AddSingleton(checkpoints);
            // Registered first so AddReactor keeps this instance instead of activating its own.
            builder.Services.AddSingleton(reactor);
            builder.AddReactor<TReactor>(workloadName, pattern);
        });
        return await application.RunProcessorUntilIdleAsync<TReactor>(tenant, ct).ConfigureAwait(false);
    }

    /// <summary>Runs the reactor over one tenant-wide fact at its real stream address.</summary>
    /// <remarks>Each call builds a new store, so only a run that saved no progress can be repeated.</remarks>
    public static async Task<ProjectionCheckpoint> RunAsync<TReactor>(TReactor reactor,
        IProjectionCheckpointStore checkpoints, string workloadName, EventStreamAddress stream, DomainEvent trigger,
        CancellationToken ct = default)
        where TReactor : class, IReactor
    {
        ArgumentNullException.ThrowIfNull(stream);
        var store = new InMemoryEventStore();
        await store.AppendAsync(stream, 0, [trigger], ct).ConfigureAwait(false);
        return await RunAsync(reactor, checkpoints, new TenantId(stream.Realm), workloadName,
            EventStreamPattern.ForTenant(), store, ct).ConfigureAwait(false);
    }
}
