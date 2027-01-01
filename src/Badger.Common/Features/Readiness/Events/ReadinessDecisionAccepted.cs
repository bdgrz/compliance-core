using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Readiness.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.Readiness.Events;

/// <summary>
///     The root native acceptance of a management readiness decision. It seals the latest adoption generation and the
///     gap plans and references the frozen <see cref="ReadinessDecisionIntent" />; the decision is only recorded once
///     <see cref="ReadinessDecisionRecorded" /> follows.
/// </summary>
[Discriminator("bdgrz.program-readiness.readiness-decision-accepted", 1)]
public sealed record ReadinessDecisionAccepted(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
