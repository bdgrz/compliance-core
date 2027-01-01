using Cntryl.Portia;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Proofs.Models;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Events;

namespace Badger.Features.Tenants.Commands;

/// <summary>Records an uncertain provider outcome; the same invitation attempt must never be sent again.</summary>
[Discriminator("bdgrz.tenant-invitation.delivery.record-unknown", 1)]
public sealed record RecordTenantInvitationDeliveryUnknown(Uuid CommandId,
    SourceFactProof<TenantMemberInvited> Source, Uuid TenantId, Uuid InvitationId, Uuid AttemptId,
    string FailureCode, DateTimeOffset RecordedAt) : ITenantInvitationDeliveryReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
