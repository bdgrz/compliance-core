using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Tenants.Events;

/// <summary>
///     An invitation was accepted by an authenticated user who proved the invited mailbox. The fact is the native
///     acceptance of the invitation's acceptance operation and freezes the exact terms the reaction provisions.
///     <paramref name="GuestProgramIdsManifest" /> references the complete ordered guest program scope.
/// </summary>
[Discriminator("bdgrz.tenant-invitation.accepted", 1)]
public sealed record TenantInvitationAccepted(Uuid TenantId, Uuid InvitationId, Uuid UserId, string EmailAddress,
    string Affiliation, bool Administrator, string? BuiltInRole, ImmutableContentRef? GuestProgramIdsManifest,
    DateOnly? GuestExpiresOn, DateTimeOffset AcceptedAt, Uuid InvitedBy, string? InvitedByDisplay,
    OperationProvenance Operation, ImmutableContentRef? FirstResponse) : DomainEvent, INativeOperationFact;
