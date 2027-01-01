using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Contracts;
using Badger.Features.Operations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AuditPopulations.Events;

/// <summary>Compact native period authority advance with independently verified immutable current content.</summary>
[Discriminator("bdgrz.auditpopulations.observation-period-close-frozen", 1)]
public sealed record ObservationPeriodCloseFrozen(
    Uuid TenantId,
    Uuid SubjectId,
    long Revision,
    Uuid? ActorMemberId,
    ImmutableContentRef Change,
    DateTimeOffset OccurredAt,
    OperationProvenance Operation,
    Uuid CalendarAuthorizationId,
    long CalendarGeneration,
    ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult,
    long NativeSequence,
    TypeIIPeriodAuthorityHeader Header,
    ImmutableContentRef CurrentContent,
    ImmutableContentRef CalendarIntent) : DomainEvent, ITypeIIPeriodStateFact;
