using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Models;
namespace Badger.Features.Providers.Events;

/// <summary>
///     The admitted review was recorded as an immutable fact once its report use was held. The complete
///     <see cref="ProviderReviewContent" /> is immutable content; the provider revision and materiality are the
///     observed historical facts of the recording.
/// </summary>
[Discriminator("bdgrz.provider.review.recorded", 1)]
public sealed record ProviderReviewRecorded(Uuid TenantId, Uuid ReviewId, Uuid ProviderId, Uuid RequestId,
    ImmutableContentRef ContentContent, long ProviderRevision, string? ProviderMateriality,
    long? AssuranceReportRevision, ActorReference Actor, DateTimeOffset RecordedAt, OperationProvenance Operation,
    ImmutableContentRef Intent, ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, INativeOperationFact;
