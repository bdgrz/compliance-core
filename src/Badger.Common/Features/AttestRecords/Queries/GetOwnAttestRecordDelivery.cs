using Cntryl.Portia;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.AttestRecords.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AttestRecords.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.attest-records.get-own-attest-record-delivery", 1)]
public sealed record GetOwnAttestRecordDelivery(Uuid TenantId, Uuid ProgramId, Uuid OwnAttestRecordDeliveryId)
    : IRequest<OwnAttestRecordDeliveryView>, IProgramReadRequest, ICallable;
