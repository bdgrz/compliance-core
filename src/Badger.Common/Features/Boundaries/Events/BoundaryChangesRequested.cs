using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Boundaries.Contracts;
using Badger.Features.Boundaries.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;

namespace Badger.Features.Boundaries.Events;

[Discriminator("bdgrz.boundary.changes_requested", 1)]
public sealed record BoundaryChangesRequested(Uuid TenantId, Uuid ProgramId, Uuid DraftVersionId, long Revision, Uuid DecisionId, Uuid ActorMemberId, string ActorDisplay, DateTimeOffset DecidedAt, Uuid? SeparationOfDutiesWaiverId = null) : DomainEvent, IBoundaryFact
{
    public OperationProvenance Operation { get; init; } = default!;
    public ImmutableContentRef? FirstResponse { get; init; }
    public ImmutableContentRef? OperationResult { get; init; }
    public BoundaryAuthorityHeader Header { get; init; } = default!;
    public ImmutableContentRef Change { get; init; } = default!;
    public ImmutableContentRef Authority { get; init; } = default!;
    public long NativeSequence { get; init; }
    public int ChangeCount { get; init; }
}
