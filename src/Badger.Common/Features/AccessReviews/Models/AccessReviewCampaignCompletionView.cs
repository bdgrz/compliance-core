using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessReviews.Models;

/// <summary>The completion attestation and the final immutable campaign snapshot.</summary>
public sealed record AccessReviewCampaignCompletionView(Uuid SnapshotId, string ContentSha256,
    string Attestation, ActorReference CompletedBy, DateTimeOffset CompletedAt);
