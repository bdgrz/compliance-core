using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Remediation.Events;

/// <summary>An open corrective action's description, owner and due date were changed.</summary>
[Discriminator("bdgrz.finding.corrective_action.changed", 1)]
public sealed record CorrectiveActionChanged(Uuid RequestId, Uuid TenantId, Uuid ProgramId, Uuid FindingId,
    long Revision, Uuid ActionId, string Description, Uuid OwnerMemberId, DateOnly DueOn,
    ActorReference ChangedBy, DateTimeOffset ChangedAt, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
