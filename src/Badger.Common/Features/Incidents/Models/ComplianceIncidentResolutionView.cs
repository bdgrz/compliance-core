using Cntryl.Portia;
using Badger.Features.Work.Commands;
namespace Badger.Features.Incidents.Models;

/// <summary>An immutable incident resolution with exact evidence and proven completed follow-up work.</summary>
public sealed record ComplianceIncidentResolutionView(
    int ContentVersion,
    string Resolution,
    DateTimeOffset ResolvedAt,
    IReadOnlyList<Uuid> EvidenceArtifactIds,
    IReadOnlyList<Uuid> ResolvedFollowUpWorkIds,
    IReadOnlyList<ComplianceIncidentFollowUpCompletionView> FollowUpCompletions,
    Uuid ResolvedByMemberId,
    string ResolvedByDisplay);
