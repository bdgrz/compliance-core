using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Evidence.Models;
namespace Badger.Features.AttestRecords.Events;

/// <summary>Records the OwnAttestRecordDeliveryRecorded domain fact for one tenant-owned subject revision.</summary>
[Discriminator("bdgrz.attestrecords.own-attest-record-delivery-recorded", 1)]
public sealed record OwnAttestRecordDeliveryRecorded(
    Uuid TenantId,
    Uuid SubjectId,
    long Revision,
    Uuid? ActorMemberId,
    DateTimeOffset OccurredAt) : DomainEvent;
