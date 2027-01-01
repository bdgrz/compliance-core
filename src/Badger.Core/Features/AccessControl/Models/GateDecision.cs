using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Processes.Models;
namespace Badger.Features.AccessControl.Models;

/// <summary>Whether a restoration receiver may apply its source change now.</summary>
public enum GateDecision
{
    /// <summary>No earlier incompatible withdrawal is unfinished and no later one superseded the restoration.</summary>
    Proceed,

    /// <summary>An earlier withdrawal of the same episode and reason is unfinished.</summary>
    Wait,

    /// <summary>A later withdrawal of the same episode and reason makes the restoration moot.</summary>
    Superseded,

    /// <summary>The guard holds no pending operation with that identity.</summary>
    Unknown,
}
