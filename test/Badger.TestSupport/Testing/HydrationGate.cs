using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Testing;

/// <summary>Holds hydrations of one aggregate type until every racer has loaded the stream.</summary>
sealed class HydrationGate<TOwner>(IAggregateReader inner, int participants) : IAggregateReader where TOwner : Aggregate
{
    readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
    int _arrived;

    public async ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate,
        CancellationToken ct = default) where TAggregate : Aggregate
    {
        var hydrated = await inner.HydrateAsync(aggregate, ct);
        if (hydrated is not TOwner)
            return hydrated;
        if (Interlocked.Increment(ref _arrived) >= participants)
            _released.TrySetResult();
        await _released.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);
        return hydrated;
    }
}
