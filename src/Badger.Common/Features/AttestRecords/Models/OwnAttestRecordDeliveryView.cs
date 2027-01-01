using Cntryl.Portia;
using Badger.Features.AttestRecords.Commands;
namespace Badger.Features.AttestRecords.Models;

/// <summary>Attributed delivery and verification receipt.</summary>
public sealed record OwnAttestRecordDeliveryView(Uuid TenantId, Uuid ProgramId, Uuid OwnAttestRecordDeliveryId, string Status, string? RecipientReference, DateTimeOffset? DeliveredAt, DateTimeOffset? VerifiedAt);
