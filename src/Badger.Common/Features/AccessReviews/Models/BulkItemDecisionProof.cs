using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Retention.Models;
namespace Badger.Features.AccessReviews.Models;

/// <summary>
///     The publication proof of one item: the hold the batch acquired and the exact provisional decision fact
///     (stream, event and position) it applied. The batch publishes only the complete set.
/// </summary>
public sealed record BulkItemDecisionProof(Uuid ItemId, NativeFactReference Hold, NativeFactReference Decision)
{
    /// <summary>Schema of the content written to the immutable store.</summary>
    public const string Schema = "bulk-access-decision-item-proof.v1";
}
