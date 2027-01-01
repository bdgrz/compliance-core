using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.UserIdentities.Commands;
namespace Badger.Features.UserIdentities.Events;

/// <summary>The native acceptance of <see cref="TestTenantIdentityProvider" />: a request to test one exact credential epoch.</summary>
[Discriminator("bdgrz.user-identities.tenant-identity-provider-test-requested", 1)]
public sealed record TenantIdentityProviderTestRequested(
    Uuid TenantId,
    Uuid ProviderConnectionId,
    string TestKey,
    long CredentialRevision,
    Uuid RequestedByMemberId,
    string RequestedByDisplay,
    DateTimeOffset RequestedAt,
    OperationProvenance Operation,
    ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
