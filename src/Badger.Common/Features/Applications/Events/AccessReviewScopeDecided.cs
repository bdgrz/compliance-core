using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.Applications.Events;

/// <summary>An attributable immutable personal scope decision at the exact named instance revision.</summary>
[Discriminator("bdgrz.system_instance.access_review_scope.decided", 2)]
public sealed record AccessReviewScopeDecided(Uuid TenantId, Uuid ApplicationId, Uuid SystemInstanceId,
    long SystemInstanceRevision, Uuid DecisionId, long Sequence, DateTimeOffset EffectiveFrom,
    ImmutableContentRef Content, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
