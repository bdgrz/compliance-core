using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.E2E;

/// <summary>
///     Owns one broker stack per test class. Workers scan shared tenant/identity source patterns,
///     so unique tenant and application names alone do not isolate earlier classes' history.
///     <see cref="BrokerCollectionDefinition" /> runs the classes one at a time.
/// </summary>
public sealed class BrokerStackFixture : IAsyncLifetime
{
    BrokerStack? _stack;

    public string WebSocketEndpoint =>
        (_stack ?? throw new InvalidOperationException("The broker has not started.")).WebSocketEndpoint;

    public async ValueTask InitializeAsync()
        => await StartAsync(CancellationToken.None);

    public async Task StartAsync(CancellationToken ct)
    {
        if (_stack is not null)
            throw new InvalidOperationException("The broker fixture has already started.");
        _stack = new BrokerStack();
        await _stack.StartAsync(ct);
    }

    public ValueTask DisposeAsync() => _stack?.DisposeAsync() ?? ValueTask.CompletedTask;
}
