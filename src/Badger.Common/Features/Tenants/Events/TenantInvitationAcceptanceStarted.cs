using Cntryl.Portia;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Tenants.Events;

/// <summary>
///     An invitation's acceptance was reserved for one authenticated user before Member episode admission began.
///     The original acceptance time and guest scope let a retry resume without extending the invitation or changing
///     the terms after the Member owner has committed.
/// </summary>
[Discriminator("bdgrz.tenant-invitation.acceptance_started", 1)]
public sealed record TenantInvitationAcceptanceStarted(Uuid TenantId, Uuid InvitationId, Uuid UserId,
    DateTimeOffset StartedAt, ImmutableContentRef? AcceptedGuestProgramIdsManifest) : DomainEvent;
