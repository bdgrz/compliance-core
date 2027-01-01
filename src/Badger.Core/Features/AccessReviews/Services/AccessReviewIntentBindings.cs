using Badger.Features.Content.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.UserIdentities.Models;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.AccessReviews.Services;

/// <summary>Requires the immutable intent to preserve the exact first-owner native acceptance header.</summary>
static class AccessReviewIntentBindings
{
    public static DurableIntentHeader HeaderOf(OperationProvenance operation) =>
        new(operation.RootOperationId, operation.FirstOwner ?? operation.Owner, operation.AffectedOwner,
            operation.ExpectedRevisionOwner, operation.Actor, operation.Episode, operation.OriginalExpectedRevision,
            operation.AuthoredIntentSha256, operation.AcceptedAt);

    public static void Require(DurableIntentHeader header, OperationProvenance operation)
    {
        if (header.RootOperationId != operation.RootOperationId || header.FirstOwner != operation.FirstOwner ||
            header.AffectedOwner != operation.AffectedOwner || header.ExpectedRevisionOwner != operation.ExpectedRevisionOwner ||
            header.OriginalActor != operation.Actor || header.Episode != operation.Episode ||
            header.OriginalExpectedRevision != operation.OriginalExpectedRevision ||
            header.AuthoredIntentSha256 != operation.AuthoredIntentSha256 || header.AcceptedAt != operation.AcceptedAt)
            throw new ImmutableContentIntegrityException("The frozen intent differs from its exact native first-owner acceptance header.");
    }
}
