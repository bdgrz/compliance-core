using System.Reflection;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Badger.Tests.Testing;

public static class ReactorScenarioExtensions
{
    public static Task RunAsync<TReactor>(this ReactorScenario scenario, TReactor reactor,
        CancellationToken ct = default)
        where TReactor : class, IReactor =>
        RunAsync(scenario, reactor, null, WorkloadName<TReactor>(), EventStreamPattern.ForTenant(), ct);

    public static Task RunAsync<TReactor>(this ReactorScenario scenario, TReactor reactor,
        IProjectionCheckpointStore checkpoints, CancellationToken ct = default)
        where TReactor : class, IReactor =>
        RunAsync(scenario, reactor, checkpoints, WorkloadName<TReactor>(), EventStreamPattern.ForTenant(), ct);

    public static Task RunAsync<TReactor>(this ReactorScenario scenario, TReactor reactor,
        string workloadName, EventStreamPattern pattern, CancellationToken ct = default)
        where TReactor : class, IReactor =>
        RunAsync(scenario, reactor, null, workloadName, pattern, ct);

    public static Task RunAsync<TReactor>(this ReactorScenario scenario, TReactor reactor,
        IProjectionCheckpointStore? checkpoints, string workloadName, EventStreamPattern pattern,
        CancellationToken ct = default)
        where TReactor : class, IReactor =>
        scenario.RunAsync<TReactor>(builder =>
        {
            // Registered first so AddReactor keeps this instance instead of activating its own.
            builder.Services.AddSingleton(reactor);
            builder.AddReactor<TReactor>(workloadName, pattern);
            if (checkpoints is not null)
                builder.Services.AddSingleton(checkpoints);
        }, ct);

    static string WorkloadName<TReactor>() =>
        typeof(TReactor).GetField("WorkloadName", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as string
        ?? typeof(TReactor).Name;
}
