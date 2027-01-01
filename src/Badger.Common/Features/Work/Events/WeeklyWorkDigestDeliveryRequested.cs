using Cntryl.Portia;
using Badger.Features.Work.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Work.Commands;
namespace Badger.Features.Work.Events;

/// <summary>Records one deterministic email delivery attempt for a scheduled weekly digest.</summary>
[Discriminator("bdgrz.work.weekly-digest.delivery-requested", 2)]
public sealed record WeeklyWorkDigestDeliveryRequested(
    Uuid TenantId,
    Uuid DigestId,
    Uuid MemberId,
    long Revision,
    int AttemptNumber,
    string DeliveryKey,
    ActorReference RequestedBy,
    DateTimeOffset RequestedAt) : DomainEvent, IWeeklyWorkDigestOperationFact
{
    public OperationProvenance Operation { get; init; } = null!;
    public DeliverWeeklyWorkDigest Authored { get; init; } = null!;
    public ActorAttribution OriginalActor { get; init; } = null!;
    public SourceFactProof<WeeklyWorkDigestScheduled> SourceProof { get; init; } = null!;
    public bool NoChange { get; init; }
    public ImmutableContentRef Change { get; init; } = null!;
    public ImmutableContentRef ResponseContent { get; init; } = null!;
    public ImmutableContentRef? FirstResponse { get; init; }
    public ImmutableContentRef? OperationResult { get; init; }
}
