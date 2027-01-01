using Cntryl.Portia;
using Badger.Features.AttestRecords.Commands;
namespace Badger.Features.Exports.Models;

/// <summary>The recipient and receipt retained for final export delivery.</summary>
public sealed record ClientExportDeliveryView(
    string Recipient,
    string DeliveryReference,
    Uuid ArchiveArtifactId,
    string ArchiveSha256,
    Uuid RecordedByMemberId,
    string RecordedByDisplay,
    DateTimeOffset DeliveredAt);
