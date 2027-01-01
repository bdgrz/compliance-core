using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.PolicyDistribution.Services;

/// <summary>
///     The replayed audience membership of one person in a campaign: how and when the person was included, and the
///     campaign fact that last included the person. The results of the person live on the participant owner.
/// </summary>
sealed class CampaignParticipant(Uuid personId, string displayName, string workerType,
    string? department, bool launchMember, string inclusion, Uuid includedBy, DateOnly dueOn,
    NativeFactReference includingFact)
{
    public Uuid PersonId { get; } = personId;
    public string DisplayName { get; set; } = displayName;
    public string WorkerType { get; set; } = workerType;
    public string? Department { get; set; } = department;
    public bool LaunchMember { get; } = launchMember;
    public string Inclusion { get; set; } = inclusion;
    public Uuid IncludedBy { get; set; } = includedBy;
    public DateOnly DueOn { get; set; } = dueOn;
    public string? RemovedReason { get; set; }
    public Uuid? RemovedBy { get; set; }
    public NativeFactReference IncludingFact { get; set; } = includingFact;
    public bool IsActive => RemovedReason is null;
}
