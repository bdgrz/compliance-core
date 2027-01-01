using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Work.Commands;
namespace Badger.Features.Incidents.Models;

/// <summary>
///     A resolution whose follow-up completions were verified against their committed native facts. The incident
///     never accepts a work item as complete from a caller-supplied identifier.
/// </summary>
/// <param name="Resolution">The resolution rationale.</param>
/// <param name="ResolvedAt">When the incident was resolved.</param>
/// <param name="EvidenceArtifactIds">The governed evidence artifacts.</param>
/// <param name="Completions">One verified completion per assessed follow-up work item.</param>
public sealed record VerifiedIncidentResolution(string Resolution, DateTimeOffset ResolvedAt,
    IReadOnlyList<Uuid> EvidenceArtifactIds, IReadOnlyList<ComplianceIncidentFollowUpCompletionView> Completions);
