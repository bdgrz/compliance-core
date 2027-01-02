using Cntryl.Portia;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.SourceUse.Contracts;
namespace Badger.Features.Risks.Events;

/// <summary>A risk decision no longer holds the accepted control treatment of a mitigated risk; the logical revision does not advance.</summary>
[Discriminator("bdgrz.risk-control-treatment.decision-use-settled", 1)]
public sealed record RiskTreatmentDecisionUseSettled(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, ISourceUseFact;
