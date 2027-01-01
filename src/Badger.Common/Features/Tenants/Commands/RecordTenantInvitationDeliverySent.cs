using Cntryl.Portia;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Proofs.Models;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Events;
namespace Badger.Features.Tenants.Commands;

/// <summary>Records that the provider accepted the delivery attempt; a callback of another attempt is stale.</summary>
[Discriminator("bdgrz.tenant-invitation.delivery.record-sent", 1)]
public sealed record RecordTenantInvitationDeliverySent(Uuid CommandId, SourceFactProof<TenantMemberInvited> Source,
    Uuid TenantId, Uuid InvitationId, Uuid AttemptId, DateTimeOffset SentAt) : ITenantInvitationDeliveryReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
