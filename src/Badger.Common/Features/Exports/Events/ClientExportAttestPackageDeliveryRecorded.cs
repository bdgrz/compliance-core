using Cntryl.Portia;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Exports.Commands;
using Badger.Features.Exports.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.Exports.Events;

/// <summary>Records the audit-software delivery decision for an exact attest package.</summary>
[Discriminator("bdgrz.exports.client-export-attest-package-delivery-recorded", 1)]
public sealed record ClientExportAttestPackageDeliveryRecorded(
    Uuid TenantId,
    Uuid SubjectId,
    long Revision,
    Uuid? ActorMemberId,
    ClientExportView State,
    DateTimeOffset OccurredAt) : DomainEvent;
