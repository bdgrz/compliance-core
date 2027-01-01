using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Retention.Models;

public sealed record ArtifactLegalHoldView(Uuid HoldId, string Reason,
    Badger.Features.AccessControl.Models.ActorReference PlacedBy, DateTimeOffset PlacedAt,
    string? ReleaseReason = null, Badger.Features.AccessControl.Models.ActorReference? ReleasedBy = null,
    DateTimeOffset? ReleasedAt = null);
