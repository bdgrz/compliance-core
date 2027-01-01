using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Retention.Models;

/// <summary>A reviewed classification bound to one exact, immutable artifact identity.</summary>
public sealed record EvidenceHandlingPolicyView(
    Uuid TenantId,
    Uuid ArtifactId,
    ArtifactRetentionSource Source,
    ulong SourcePosition,
    long ContentLength,
    string SourceState,
    string SourceHandlingClass,
    string HandlingClass,
    long PolicyVersion,
    long Revision,
    string Rationale,
    ActorReference AssignedBy,
    DateTimeOffset AssignedAt,
    IReadOnlyList<EvidenceHandlingPolicyHistoryEntry> History);
