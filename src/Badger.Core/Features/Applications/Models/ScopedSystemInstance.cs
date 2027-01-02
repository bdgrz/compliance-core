using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Applications.Aggregates;
using Badger.Features.Applications.Events;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Applications.Models;

/// <summary>
/// The facts a scope decision needs about one system instance, whether it was registered in its
/// own stream or declared in a legacy application stream.
/// </summary>
public sealed record ScopedSystemInstance(Uuid Id, Uuid ApplicationId, long Revision,
    bool IsRetired, Uuid RegisteredByMemberId)
{
    /// <summary>Every member linked to the current access owner; each one is the access owner.</summary>
    public IReadOnlyList<Uuid> AccessOwnerMemberIds { get; init; } = [];

    public static ScopedSystemInstance From(DeclaredSystemInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        return new ScopedSystemInstance(instance.Id, instance.ApplicationId, instance.Revision,
            instance.IsRetired, instance.RegisteredByMemberId);
    }

    /// <summary>A legacy application-stream declaration has one immutable revision.</summary>
    public static ScopedSystemInstance FromLegacy(SystemInstanceDeclared declared)
    {
        ArgumentNullException.ThrowIfNull(declared);
        return new ScopedSystemInstance(declared.SystemInstanceId, declared.ApplicationId, 1,
            false, declared.ActorMemberId);
    }
}
