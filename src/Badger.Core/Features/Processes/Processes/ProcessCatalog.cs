using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.Processes.Processes;

/// <summary>Registered process definitions, looked up by name or by root source fact kind.</summary>
public sealed class ProcessCatalog
{
    readonly Dictionary<string, ProcessDefinition> _byName = [with(StringComparer.Ordinal)];
    readonly Dictionary<string, ProcessDefinition> _byRoot = [with(StringComparer.Ordinal)];

    public ProcessCatalog(IEnumerable<ProcessDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        foreach (var definition in definitions)
        {
            if (!_byName.TryAdd(definition.Name, definition))
                throw new InvalidOperationException($"Process {definition.Name} is defined twice.");
            foreach (var root in definition.RootSourceEvents)
            {
                if (!_byRoot.TryAdd(root, definition))
                    throw new InvalidOperationException($"Root fact {root} starts two processes.");
            }
        }
    }

    /// <summary>All registered definitions.</summary>
    public IReadOnlyCollection<ProcessDefinition> Definitions => _byName.Values;

    /// <summary>Finds a definition by process name.</summary>
    public ProcessDefinition Get(string name) => _byName.TryGetValue(name, out var definition)
        ? definition
        : throw new KeyNotFoundException($"Process {name} is not registered.");

    /// <summary>Finds the process a root fact kind starts, if any.</summary>
    public ProcessDefinition? ForRoot(string rootEventName) => _byRoot.GetValueOrDefault(rootEventName);
}
