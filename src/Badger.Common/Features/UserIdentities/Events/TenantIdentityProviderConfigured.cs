using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.UserIdentities.Commands;
namespace Badger.Features.UserIdentities.Events;

/// <summary>
///     The native acceptance of <see cref="ConfigureTenantIdentityProvider" />: public OIDC configuration and a
///     reference to the protected content that holds the secret-store pointer, never the pointer itself.
/// </summary>
[Discriminator("bdgrz.useridentities.tenant-identity-provider-configured", 2)]
public sealed record TenantIdentityProviderConfigured(
    Uuid TenantId,
    Uuid ProviderConnectionId,
    string Issuer,
    string ClientId,
    IReadOnlyList<string> AllowedAudiences,
    ImmutableContentRef CredentialReference,
    Uuid ActorMemberId,
    string ActorDisplay,
    DateTimeOffset ConfiguredAt,
    OperationProvenance Operation,
    ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
