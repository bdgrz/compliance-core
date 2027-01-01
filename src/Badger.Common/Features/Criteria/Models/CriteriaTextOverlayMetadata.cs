using Badger.Features.AccessControl.Models;
namespace Badger.Features.Criteria.Models;

public sealed record CriteriaTextOverlayMetadata(long Revision, string Supplier, string LicenseReference,
    CriteriaOverlayUsageFlags AllowedUses, ActorReference Actor, DateTimeOffset RecordedAt);
