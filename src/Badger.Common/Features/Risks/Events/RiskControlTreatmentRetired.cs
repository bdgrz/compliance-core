using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Risks.Events;

/// <summary>An accepted control treatment assertion was withdrawn; its history is kept.</summary>
[Discriminator("bdgrz.risk.control_treatment.retired", 2)]
public sealed record RiskControlTreatmentRetired(Uuid TenantId, Uuid ProgramId, Uuid RiskId, long Revision,
    Uuid TreatmentId, string Rationale, ActorReference RetiredBy, DateTimeOffset RetiredAt,
    OperationProvenance Operation, ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, INativeOperationFact;
