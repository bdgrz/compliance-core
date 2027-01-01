using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Work.Commands;
namespace Badger.Features.Risks.Events;

/// <summary>
///     Accountable treatment work was added to the risk. <paramref name="ActionContent" /> is the complete open
///     <see cref="RiskTreatmentActionView" />; the logical id of the operation is the action id and the revision is one.
/// </summary>
[Discriminator("bdgrz.risk.treatment_action.added", 2)]
public sealed record RiskTreatmentActionAdded(Uuid TenantId, Uuid ProgramId, Uuid RiskId, long Revision,
    ImmutableContentRef ActionContent, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
