using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.UserIdentities.Commands;
namespace Badger.Features.UserIdentities.Events;

/// <summary>The native acceptance of <see cref="DisableTenantIdentityProvider" />; a disabled connection stays terminal.</summary>
[Discriminator("bdgrz.useridentities.tenant-identity-provider-disabled", 2)]
public sealed record TenantIdentityProviderDisabled(
    Uuid TenantId,
    Uuid ProviderConnectionId,
    string Rationale,
    Uuid ActorMemberId,
    string ActorDisplay,
    DateTimeOffset DisabledAt,
    OperationProvenance Operation,
    ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
