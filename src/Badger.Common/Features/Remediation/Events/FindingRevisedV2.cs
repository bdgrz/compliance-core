using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Remediation.Events;

/// <summary>An attributable severity, ownership, due-date, scope or root-cause change.</summary>
[Discriminator("bdgrz.finding.revised", 3)]
public sealed record FindingRevisedV2(Uuid RequestId, Uuid TenantId, Uuid ProgramId, Uuid FindingId, long Revision,
    string Severity, Uuid OwnerMemberId, DateOnly DueOn, string AffectedScope, string? RootCause,
    string Reason, ActorReference RevisedBy, DateTimeOffset RevisedAt, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
