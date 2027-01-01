using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Readiness.Models;
namespace Badger.Features.Readiness.Events;

/// <summary>
///     A gap plan was recorded as the root native fact of its operation. <c>Revision</c> is the gap plan revision after
///     this plan and <c>PlanContent</c> the complete <see cref="ReadinessGapPlanView" />.
/// </summary>
[Discriminator("bdgrz.readiness.gap.planned", 1)]
public sealed record ReadinessGapPlanned(Uuid TenantId, Uuid ProgramId, long Revision,
    ImmutableContentRef PlanContent, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
