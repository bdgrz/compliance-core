using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Readiness.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.Readiness.Events;

/// <summary>
///     The Type I entry decision was recorded once every gap plan was held. <c>DecisionContent</c> is the complete
///     <see cref="TypeIEntryDecisionView" /> with its frozen unresolved items, <c>DecisionProofs</c> the complete
///     manifest of the held gap plan proofs, and <c>OperationResult</c> the original typed result of the command.
/// </summary>
[Discriminator("bdgrz.readiness.type_i_entry.decided", 1)]
public sealed record TypeIEntryDecisionRecorded(Uuid TenantId, Uuid ProgramId, long Revision,
    ImmutableContentRef DecisionContent, OperationProvenance Operation, Uuid AssessmentId, Uuid DecisionId,
    ImmutableContentRef DecisionProofs, ImmutableContentRef Intent, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
