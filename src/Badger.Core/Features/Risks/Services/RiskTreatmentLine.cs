using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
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
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Risks.Events;
namespace Badger.Features.Risks.Services;

/// <summary>
///     One treatment of a (risk, control) assertion line as the line's facts left it: the proposal, the review that
///     decided it and the retirement that withdrew it. The line identity is the logical id of the proposal.
/// </summary>
public sealed class RiskTreatmentLine(RiskControlTreatmentProposed proposed)
{
    /// <summary>The proposal fact.</summary>
    public RiskControlTreatmentProposed Proposed { get; } = proposed;

    /// <summary>The treatment identity: the logical id of the proposing operation.</summary>
    public Uuid TreatmentId => Proposed.Operation.LogicalId;

    /// <summary>The proposer member recorded with the proposal.</summary>
    public Uuid ProposerMemberId => Proposed.ProposerMemberId;

    /// <summary>The current status.</summary>
    public string Status { get; internal set; } = RiskStates.TreatmentProposed;

    /// <summary>The review fact, once decided.</summary>
    public RiskControlTreatmentReviewed? Reviewed { get; internal set; }

    /// <summary>The retirement fact, once withdrawn.</summary>
    public RiskControlTreatmentRetired? Retired { get; internal set; }
}
