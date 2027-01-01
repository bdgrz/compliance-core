using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AdvisorCollaboration.Events;

/// <summary>The handoff was closed; feedback admitted before the closure is still materialized.</summary>
[Discriminator("bdgrz.advisor-handoff.closed", 2)]
public sealed record AdvisorHandoffClosed(Uuid TenantId, Uuid ProgramId, Uuid HandoffId, long Revision,
    ImmutableContentRef Authored, ActorReference ClosedBy, DateTimeOffset ClosedAt, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
