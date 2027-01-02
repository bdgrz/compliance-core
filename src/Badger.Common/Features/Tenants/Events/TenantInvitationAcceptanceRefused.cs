using Cntryl.Portia;
namespace Badger.Features.Tenants.Events;

/// <summary>The Member owner refused the reserved acceptance because the user already has a live episode.</summary>
[Discriminator("bdgrz.tenant-invitation.acceptance_refused", 1)]
public sealed record TenantInvitationAcceptanceRefused(Uuid TenantId, Uuid InvitationId, Uuid UserId,
    string EmailAddress, string Reason) : DomainEvent;
