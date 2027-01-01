using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceUse.Contracts;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceUse.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SourceUse.Services;
namespace Badger.Features.SourceUse.Services;

/// <summary>Explicit request-local history selection made before aggregate replay.</summary>
public static class SourceUseSelection
{
    /// <summary>Selects the exact historical reservation keys needed by this reader or receiver.</summary>
    public static TOwner ForSourceUses<TOwner>(this TOwner owner, params ReservationKey[] keys)
        where TOwner : Aggregate, ISourceUseOwner
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(keys);
        foreach (var key in keys)
            owner.Uses.Select(key);
        return owner;
    }
    /// <summary>Selects one exact key derived from the unhydrated owner's immutable stream identity.</summary>
    public static TOwner ForSourceUse<TOwner>(this TOwner owner, Func<TOwner, ReservationKey> select)
        where TOwner : Aggregate, ISourceUseOwner
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(select);
        return owner.ForSourceUses(select(owner));
    }
}
