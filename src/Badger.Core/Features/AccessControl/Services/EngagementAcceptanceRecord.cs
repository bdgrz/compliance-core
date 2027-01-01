using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessControl.Services;

/// <summary>
///     The facts of one acceptance or staff assignment on its engagement owner, in the order they were appended. The
///     operation pins the engagement content from its root admission until it records or rejects.
/// </summary>
public sealed class EngagementAcceptanceRecord(DomainEvent requested, EngagementIndependenceOperationKind kind)
{
    /// <summary>The root admission, which freezes the operation intent and pins the engagement content.</summary>
    public DomainEvent Requested { get; } = requested;

    /// <summary>Whether this is an acceptance or a positive staff assignment.</summary>
    public EngagementIndependenceOperationKind Kind { get; } = kind;

    /// <summary>The frozen intent of the operation.</summary>
    public ImmutableContentRef Intent { get; init; } = default!;

    /// <summary>The irreversible authorization, once appended.</summary>
    public EngagementPracticeCommitmentsAuthorized? Authorized { get; internal set; }

    /// <summary>The pre-authorization rejection, once appended.</summary>
    public DomainEvent? Rejected { get; internal set; }

    /// <summary>The recorded acceptance or assignment, once appended.</summary>
    public DomainEvent? Completed { get; internal set; }

    /// <summary>The terminal fact: the completion, or the rejection.</summary>
    public DomainEvent? Terminal => Completed ?? Rejected;

    /// <summary>True while the operation still pins the engagement content.</summary>
    public bool IsPending => Terminal is null;

    /// <summary>The root admission as a native operation fact.</summary>
    public INativeOperationFact RequestedOperation => (INativeOperationFact)Requested;
}
