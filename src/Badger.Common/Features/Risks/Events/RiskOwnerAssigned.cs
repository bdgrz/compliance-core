using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Risks.Models;
namespace Badger.Features.Risks.Events;

/// <summary>
///     A governed workforce person became the risk owner. <paramref name="OwnerContent" /> is the complete
///     <see cref="RiskOwnerView" />.
/// </summary>
[Discriminator("bdgrz.risk.owner.assigned", 2)]
public sealed record RiskOwnerAssigned(Uuid TenantId, Uuid ProgramId, Uuid RiskId, long Revision,
    ImmutableContentRef OwnerContent, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
