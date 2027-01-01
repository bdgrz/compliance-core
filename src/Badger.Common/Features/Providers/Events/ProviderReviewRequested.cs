using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Models;
namespace Badger.Features.Providers.Events;

/// <summary>
///     A personal provider review was admitted as the root fact of its owner. <paramref name="Intent" /> is the
///     frozen <see cref="ProviderReviewIntent" />; nothing about the review is recorded by admission alone.
/// </summary>
[Discriminator("bdgrz.provider-assurance-review.provider-review-requested", 1)]
public sealed record ProviderReviewRequested(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
