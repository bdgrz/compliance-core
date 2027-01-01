using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.PolicyDistribution.Queries;
namespace Badger.Features.Providers.Models;

/// <summary>
///     The immutable proof that fenced a pending review: the permanent source mismatch that makes it impossible to
///     record. It names the review only, so every retry of the abort writes identical content.
/// </summary>
public sealed record ProviderReviewFailureProof(Uuid ReviewId, string Reason)
{
    /// <summary>The reason recorded when the pinned report revision is no longer the held one.</summary>
    public const string SourceMismatch = "source_mismatch";
}
