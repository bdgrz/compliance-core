using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.Retention.Events;

[Discriminator("bdgrz.artifact_retention.legal_hold_released", 1)]
public sealed record ArtifactLegalHoldReleased(ArtifactRetentionSource Source, long Revision, ulong SourcePosition,
    Uuid HoldId, string Reason, Badger.Features.AccessControl.Models.ActorReference RecordedBy, DateTimeOffset RecordedAt,
    OperationProvenance Operation, ImmutableContentRef? FirstResponse = null,
    ImmutableContentRef? OperationResult = null) : DomainEvent, INativeOperationFact;
