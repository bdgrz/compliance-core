using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Operations.Events;

/// <summary>
///     A pending plan version on one control's plan line. The logical id of <paramref name="Operation" /> is the
///     immutable plan version id; the complete <see cref="ControlOperatingPlanView" /> is verified immutable content.
///     <paramref name="ReplacedPlanVersionId" /> names the plan that was still pending and that this proposal ends.
/// </summary>
[Discriminator("bdgrz.control.operating_plan.proposed", 2)]
public sealed record ControlOperatingPlanProposed(Uuid TenantId, Uuid ProgramId, Uuid ControlId, long Revision,
    ImmutableContentRef PlanContent, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult, Uuid? ReplacedPlanVersionId = null) : DomainEvent, INativeOperationFact;
