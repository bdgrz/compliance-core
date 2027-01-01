using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Readiness.Events;

/// <summary>
///     Advisor feedback was recorded on a gap as the root native fact of its operation. <c>Revision</c> is the gap plan
///     revision at the annotation, which an annotation never advances.
/// </summary>
[Discriminator("bdgrz.readiness.gap.annotated", 1)]
public sealed record ReadinessGapAnnotated(Uuid TenantId, Uuid ProgramId, long Revision,
    ImmutableContentRef AnnotationContent, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
