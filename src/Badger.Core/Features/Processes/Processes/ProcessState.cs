using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.Processes.Processes;

/// <summary>Lifecycle of a process record. Only Pending and Aborting records are resumed.</summary>
public enum ProcessState
{
    /// <summary>Stages remain to dispatch.</summary>
    Pending,

    /// <summary>An abort was requested; abort receivers fence first, then settle/release stages run.</summary>
    Aborting,

    /// <summary>Every stage completed, or a receiver proved supersession.</summary>
    Completed,

    /// <summary>Abort receivers and settlement stages completed.</summary>
    Aborted,

    /// <summary>
    /// A receiver returned conflicting intent or an invalid proof, or stayed transient past the attempt limit. An
    /// operator resumes or aborts it.
    /// </summary>
    Quarantined,
}
