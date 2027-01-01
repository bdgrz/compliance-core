using Cntryl.Portia;
using Badger.Features.Changes.Contracts;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Changes.Commands;
using Badger.Features.Changes.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Changes.Events;

/// <summary>One compact significant-change fact and its exact immutable local mutation.</summary>
[Discriminator("bdgrz.changes.significant-change-impact-assessed", 3)]
public sealed record SignificantChangeImpactAssessed(Uuid TenantId, Uuid SubjectId, long Revision, Uuid? ActorMemberId,
    SignificantChangeAuthorityHeader Header, ImmutableContentRef CurrentContent, ImmutableContentRef Change,
    long NativeSequence, int ChangeCount, OperationProvenance Operation, ImmutableContentRef FirstResponse,
    ImmutableContentRef OperationResult, DateTimeOffset OccurredAt) : DomainEvent, ISignificantChangeFact;
