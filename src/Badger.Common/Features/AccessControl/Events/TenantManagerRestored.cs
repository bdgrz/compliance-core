using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     The guard restored a member's availability as an administrator for <paramref name="Reason" /> after the exact
///     source restoration and current eligibility were proven.
/// </summary>
[Discriminator("bdgrz.rbac.manager_guard.restored", 2)]
public sealed record TenantManagerRestored(Uuid TenantId, Uuid MemberId, string Reason, OperationProvenance Operation,
    ImmutableContentRef Intent, ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult, TenantManagerEpisodeAuthority CurrentAuthority = null!)
    : DomainEvent, ITenantManagerAuthorityFact;
