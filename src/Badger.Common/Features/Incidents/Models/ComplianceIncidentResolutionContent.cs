using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Work.Commands;
namespace Badger.Features.Incidents.Models;

/// <summary>
///     Resolution rationale, exact evidence, and the native facts that complete every assessed follow-up work item.
///     Each fact must be a committed corrective-action completion; the incident verifies it against its stream.
/// </summary>
public sealed record ComplianceIncidentResolutionContent(
    string Resolution,
    DateTimeOffset ResolvedAt,
    IReadOnlyList<Uuid> EvidenceArtifactIds,
    IReadOnlyList<NativeFactReference> FollowUpCompletionFacts);
