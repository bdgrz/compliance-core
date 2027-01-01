using Badger.Features.AccessControl.Models;
namespace Badger.Features.Retention.Models;

/// <summary>An immutable, attributed handling-class decision.</summary>
public sealed record EvidenceHandlingPolicyHistoryEntry(
    long Revision,
    string HandlingClass,
    long PolicyVersion,
    string Rationale,
    ActorReference AssignedBy,
    DateTimeOffset AssignedAt);
