using Cntryl.Portia;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.SourceUse.Contracts;
namespace Badger.Features.Risks.Events;

/// <summary>A risk decision no longer holds the program's current risk method version; the logical revision does not advance.</summary>
[Discriminator("bdgrz.risk-method.decision-use-settled", 1)]
public sealed record RiskMethodDecisionUseSettled(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, ISourceUseFact;
