using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Retention.Models;

/// <summary>The retained non-content proof left after governed content removal.</summary>
public sealed record ArtifactDispositionTombstoneView(
    Uuid ArtifactId,
    string ContentSha256,
    long ContentLength,
    string HandlingClass,
    string RetentionPolicy,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    DateOnly RetainsThrough,
    string ApprovalRationale,
    ActorReference ApprovedBy,
    DateTimeOffset ApprovedAt,
    ActorReference DisposedBy,
    DateTimeOffset DisposedAt);
