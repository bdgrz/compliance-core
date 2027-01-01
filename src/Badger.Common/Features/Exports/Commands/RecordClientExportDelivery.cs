using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AttestRecords.Commands;
namespace Badger.Features.Exports.Commands;

/// <summary>Records the record client export delivery intent required by the owning feature workflow.</summary>
[Discriminator("bdgrz.exports.record-client-export-delivery", 2)]
public sealed record RecordClientExportDelivery(Uuid TenantId, Uuid ExportId, long ExpectedRevision,
    string Recipient, DateTimeOffset DeliveredAt, string DeliveryReference)
    : IRequest, IClientManagementMutationRequest, ICallable;
