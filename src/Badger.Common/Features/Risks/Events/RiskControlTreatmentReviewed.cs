using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Risks.Events;

/// <summary>An independent reviewer accepted or rejected the pending control treatment assertion of the line.</summary>
[Discriminator("bdgrz.risk.control_treatment.reviewed", 2)]
public sealed record RiskControlTreatmentReviewed(Uuid TenantId, Uuid ProgramId, Uuid RiskId, long Revision,
    Uuid TreatmentId, Uuid DecisionId, string Outcome, string Rationale, ActorReference Reviewer,
    DateTimeOffset ReviewedAt, Uuid? SeparationOfDutiesWaiverId, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
