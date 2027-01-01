using System.Reflection;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Programs.Projectors;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.E2E;

/// <summary>
///     Owns the local-disk recovery fixture. Restarting recreates the broker container without
///     removing its project-scoped volume so a test can distinguish process recovery from a warm
///     in-memory broker.
/// </summary>
public sealed class RestartableBrokerStackFixture : IAsyncLifetime
{
    readonly BrokerStack _stack = new("recovery.compose.yml");

    public string WebSocketEndpoint => _stack.WebSocketEndpoint;

    public async ValueTask InitializeAsync() => await _stack.StartAsync();

    public Task RestartAsync() => _stack.RestartAsync();

    public Task<PortableBrokerBackupRestore> BackupAndRestoreAsync() =>
        _stack.BackupAndRestoreAsync(typeof(ProgramDirectoryProjector).Assembly
                                         .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                                     ?? throw new InvalidOperationException("The program event-reader has no version."));

    public ValueTask DisposeAsync() => _stack.DisposeAsync();
}
