using System.Text.Json.Serialization;
using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Providers.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceUse.Contracts;
using Badger.Features.SourceUse.Models;
namespace Badger.Features.Providers.Commands;

/// <summary>
///     Settles the report use after the recorded review (irreversible decision) or after the cancellation fence
///     (canceled). <see cref="Source" /> is the terminal review fact; the receiver resolves it from the review owner
///     and never infers a cancellation from missing native state.
/// </summary>
[Discriminator("bdgrz.provider-assurance-report.settle-provider-review-use", 1)]
public sealed record SettleProviderAssuranceReportProviderReviewUse(Uuid CommandId, NativeFactReference Source,
    EventStreamAddress Target, Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent,
    Uuid SourceOwnerId, Uuid ProviderId, Uuid ReceivingOwnerId, SourceUseSettlementDisposition Disposition)
    : ISourceUseSettlement, IProviderAssuranceReceiver
{
    /// <summary>The receiving owner whose exact accepted operation this use serves.</summary>
    [JsonIgnore]
    public Uuid ReviewId => ReceivingOwnerId;

    Uuid IIdentifiedRequest.RequestId => CommandId;
}
