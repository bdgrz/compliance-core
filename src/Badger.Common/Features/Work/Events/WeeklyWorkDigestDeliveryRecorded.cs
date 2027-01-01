using Cntryl.Portia;
using Badger.Features.Work.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Work.Commands;
namespace Badger.Features.Work.Events;

/// <summary>Records the durable outcome of one exact weekly digest delivery attempt.</summary>
[Discriminator("bdgrz.work.weekly-digest.delivery-recorded", 2)]
public sealed record WeeklyWorkDigestDeliveryRecorded(
    Uuid TenantId,
    Uuid DigestId,
    Uuid MemberId,
    long Revision,
    int AttemptNumber,
    string DeliveryKey,
    string Outcome,
    string? FailureCode,
    ActorReference RecordedBy,
    DateTimeOffset AttemptedAt) : DomainEvent, IWeeklyWorkDigestOperationFact
{
    public OperationProvenance Operation { get; init; } = null!;
    public RecordWorkDigestDelivery Authored { get; init; } = null!;
    public ActorAttribution OriginalActor { get; init; } = null!;
    public SourceFactProof<WeeklyWorkDigestDeliveryRequested> SourceProof { get; init; } = null!;
    public bool NoChange { get; init; }
    public ImmutableContentRef Change { get; init; } = null!;
    public ImmutableContentRef ResponseContent { get; init; } = null!;
    public ImmutableContentRef? FirstResponse { get; init; }
    public ImmutableContentRef? OperationResult { get; init; }
}
