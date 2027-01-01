using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AdvisorCollaboration.Events;

/// <summary>A linked correction was appended to a feedback thread; the original contribution is preserved.</summary>
[Discriminator("bdgrz.advisor-feedback.corrected", 2)]
public sealed record AdvisorFeedbackCorrected(Uuid TenantId, Uuid ProgramId, Uuid HandoffId, Uuid FeedbackId,
    Uuid CorrectionId, ImmutableContentRef Authored, ActorReference CorrectedBy,
    DateTimeOffset CorrectedAt, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
