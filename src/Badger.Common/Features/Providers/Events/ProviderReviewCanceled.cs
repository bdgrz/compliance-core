using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Providers.Events;

/// <summary>
///     The pending review was canceled before it was recorded, fenced by a proven permanent source mismatch.
///     <paramref name="SourceProofs" /> is the failure proof; a recorded review is never canceled.
/// </summary>
[Discriminator("bdgrz.provider-assurance-review.provider-review-canceled", 1)]
public sealed record ProviderReviewCanceled(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
