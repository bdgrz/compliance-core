using Cntryl.Portia;
using Badger.Features.Changes.Contracts;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Changes.Commands;
using Badger.Features.Changes.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Work.Commands;
namespace Badger.Features.Changes.Events;

/// <summary>One compact significant-change fact and its exact immutable local mutation.</summary>
[Discriminator("bdgrz.changes.impact-review-work-linked", 3)]
public sealed record ImpactReviewWorkLinked(Uuid TenantId, Uuid SubjectId, long Revision, Uuid? ActorMemberId,
    SignificantChangeAuthorityHeader Header, ImmutableContentRef CurrentContent, ImmutableContentRef Change,
    long NativeSequence, int ChangeCount, OperationProvenance Operation, ImmutableContentRef FirstResponse,
    ImmutableContentRef OperationResult, DateTimeOffset OccurredAt) : DomainEvent, ISignificantChangeFact;
