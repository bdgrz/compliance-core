using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Risks.Models;
namespace Badger.Features.Risks.Events;

/// <summary>
///     A durable reassessment trigger was raised for the risk. <paramref name="TriggerContent" /> is the complete
///     <see cref="RiskReassessmentTriggerView" />.
/// </summary>
[Discriminator("bdgrz.risk.reassessment.triggered", 2)]
public sealed record RiskReassessmentTriggered(Uuid TenantId, Uuid ProgramId, Uuid RiskId, long Revision,
    ImmutableContentRef TriggerContent, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
