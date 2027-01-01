using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AdvisorCollaboration.Events;

/// <summary>The handoff was revoked; feedback admitted before the revocation is still materialized.</summary>
[Discriminator("bdgrz.advisor-handoff.revoked", 2)]
public sealed record AdvisorHandoffRevoked(Uuid TenantId, Uuid ProgramId, Uuid HandoffId, long Revision,
    ImmutableContentRef Authored, ActorReference RevokedBy, DateTimeOffset RevokedAt, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
