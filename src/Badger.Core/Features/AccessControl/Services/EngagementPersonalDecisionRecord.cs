using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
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
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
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
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessControl.Services;

/// <summary>
///     The facts of one personal decision on its engagement owner, in the order they were appended. The ordinal is the
///     admission order on the owner; it decides which materialized decision stands for its kind.
/// </summary>
public sealed class EngagementPersonalDecisionRecord(EngagementPersonalDecisionAdmitted admitted, long ordinal)
{
    /// <summary>The root admission, which freezes the decision intent and pins the engagement content.</summary>
    public EngagementPersonalDecisionAdmitted Admitted { get; } = admitted;

    /// <summary>The admission order of this decision on the engagement owner.</summary>
    public long Ordinal { get; } = ordinal;

    /// <summary>The irreversible authorization, once appended.</summary>
    public EngagementPersonalDecisionAuthorized? Authorized { get; internal set; }

    /// <summary>The pre-authorization cancellation, once appended.</summary>
    public EngagementPersonalDecisionCanceled? Canceled { get; internal set; }

    /// <summary>The materialization, once appended; it releases the engagement content pin.</summary>
    public EngagementPersonalDecisionMaterialized? Materialized { get; internal set; }

    /// <summary>True while the decision still pins the engagement content.</summary>
    public bool IsPending => Canceled is null && Materialized is null;
}
