using Badger.Features.AccessControl.Models;
using Badger.Features.AttestRecords.Commands;
namespace Badger.Features.Retention.Models;

/// <summary>An exact, attributable delivery receipt for an approved disclosure.</summary>
public sealed record ArtifactDisclosureDeliveryView(
    string DeliveryReference,
    ActorReference DeliveredBy,
    DateTimeOffset DeliveredAt,
    ulong SourcePosition);
