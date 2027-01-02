using System.Reflection;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Badger.Tests.Testing;

public static class ReactorScenarioExtensions
{
    /// <summary>Supplies committed facts at their real stream address, for reactors that verify their exact source.</summary>
    public static ReactorScenario GivenStream(this ReactorScenario scenario, EventStreamAddress stream,
        params DomainEvent[] events)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        return scenario.GivenRecords(events.Select((ev, index) => new DomainEventRecord(stream, ev, (ulong)index,
            new EventCursor(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"given:{index + 1}")))).ToArray());
    }

    public static Task RunAsync<TReactor>(this ReactorScenario scenario, TReactor reactor,
        CancellationToken ct = default)
        where TReactor : class, IReactor =>
        RunAsync(scenario, reactor, WorkloadName<TReactor>(), EventStreamPattern.ForTenant(), ct);

    public static Task RunAsync<TReactor>(this ReactorScenario scenario, TReactor reactor,
        string workloadName, EventStreamPattern pattern, CancellationToken ct = default)
        where TReactor : class, IReactor =>
        scenario.RunAsync<TReactor>(builder =>
        {
            // Registered first so AddReactor keeps this instance instead of activating its own.
            builder.Services.AddSingleton(reactor);
            builder.AddReactor<TReactor>(workloadName, pattern);
        }, ct);

    static string WorkloadName<TReactor>() =>
        typeof(TReactor).GetField("WorkloadName", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as string
        ?? typeof(TReactor).Name;
}
