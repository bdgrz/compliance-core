using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Testing;

/// <summary>Finds a test process key from its committed native root, including its source identity.</summary>
static class ProcessKeys
{
    public static async Task<ProcessKey> FindAsync(IServiceProvider provider, string process, string realm, Uuid operationId)
    {
        await using var scope = provider.CreateAsyncScope();
        var roots = scope.ServiceProvider.GetServices<ProcessDefinition>().Where(definition => definition.Name == process)
            .SelectMany(definition => definition.RootSourceEvents).ToHashSet(StringComparer.Ordinal);
        NativeFactReference? source = null;
        await foreach (var record in scope.ServiceProvider.GetRequiredService<IDomainEventReader>().ReadAsync(
                           EventStreamPattern.ForPattern(realm), EventCursor.Start, CancellationToken.None))
        {
            if (!roots.Contains(record.Event.GetType().Name) || record.Event is not INativeOperationFact fact ||
                fact.Operation.RootOperationId != operationId)
                continue;
            if (source is not null)
                throw new InvalidOperationException("The test must select one committed process root.");
            source = NativeFactReference.Of(record.Stream, record.Event);
        }
        return ProcessKey.ForRoot(process, operationId,
            source ?? throw new InvalidOperationException("The process root was not committed."));
    }
}
