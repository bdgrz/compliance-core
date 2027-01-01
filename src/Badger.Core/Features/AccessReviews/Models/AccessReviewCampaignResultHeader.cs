using Cntryl.Portia;
using Badger.Features.AccessControl.History;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
namespace Badger.Features.AccessReviews.Models;

/// <summary>Links a final campaign snapshot to the launch snapshot it completes.</summary>
public sealed record AccessReviewCampaignResultHeader(Uuid CampaignId, string Name,
    DateTimeOffset Deadline, Uuid LaunchSnapshotId, string LaunchContentSha256,
    string Attestation);
