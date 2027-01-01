using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.UserIdentities.Commands;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.UserIdentities.Events;

/// <summary>
///     The native acceptance of <see cref="RecordTenantIdentityProviderTestResult" />: a bounded safe test result for
///     the exact request event and credential epoch. Provider tokens and response bodies are never persisted.
/// </summary>
[Discriminator("bdgrz.useridentities.tenant-identity-provider-tested", 3)]
public sealed record TenantIdentityProviderTested(
    Uuid TenantId,
    Uuid ProviderConnectionId,
    Uuid TestRequestEventId,
    long CredentialRevision,
    ActorReference TestedByActor,
    TenantIdentityProviderTestResultContent Result,
    DateTimeOffset TestedAt,
    OperationProvenance Operation,
    ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
