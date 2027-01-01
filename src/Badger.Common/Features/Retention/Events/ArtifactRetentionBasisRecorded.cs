using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.Retention.Events;

[Discriminator("bdgrz.artifact_retention.basis_recorded", 1)]
public sealed record ArtifactRetentionBasisRecorded(ArtifactRetentionSource Source, long Revision, ulong SourcePosition,
    string Policy, DateOnly PeriodStart, DateOnly PeriodEnd, DateOnly RetainsThrough, string BasisKind, string Reason,
    Badger.Features.AccessControl.Models.ActorReference RecordedBy, DateTimeOffset RecordedAt,
    OperationProvenance Operation, ImmutableContentRef? FirstResponse = null,
    ImmutableContentRef? OperationResult = null) : DomainEvent, INativeOperationFact;
