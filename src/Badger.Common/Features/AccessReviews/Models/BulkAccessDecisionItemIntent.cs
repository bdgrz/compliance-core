using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.Evidence.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.AccessReviews.Models;

/// <summary>
///     One selected item of a bulk decision, taken from the server-generated preview: the item stream, the revision
///     its head had in the preview (<paramref name="ExpectedItemRevision" />), the reviewer and reviewer episode, and
///     the manifest of <see cref="BulkItemEligibilityProof" /> that names the exact head. A changed head conflicts
///     before any decision of the batch can publish.
/// </summary>
public sealed record BulkAccessDecisionItemIntent(Uuid ItemId, EventStreamAddress ItemOwner,
    ulong ExpectedItemRevision, Uuid ReviewerMemberId, Uuid ReviewerEpisodeId,
    ImmutableSelectionManifest EligibilityProofs)
{
    /// <summary>Schema of the content written to the immutable store.</summary>
    public const string Schema = "bulk-access-decision-item-intent.v1";
}
