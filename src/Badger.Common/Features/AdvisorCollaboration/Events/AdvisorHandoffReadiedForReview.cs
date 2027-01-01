using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AdvisorCollaboration.Events;

/// <summary>The handoff was opened to the assigned advisor for review.</summary>
[Discriminator("bdgrz.advisor-handoff.readied-for-review", 1)]
public sealed record AdvisorHandoffReadiedForReview(Uuid TenantId, Uuid ProgramId, Uuid HandoffId, long Revision,
    ActorReference ReadiedBy, DateTimeOffset ReadiedAt, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
