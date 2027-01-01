using Cntryl.Portia;
using Badger.Features.NativeOperations.Models;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.PolicyDistribution.Models;

public sealed record CampaignAmendmentView(long Reconciliation, Uuid PersonId,
    string DisplayName, string Reason, DateOnly? DueOn, Uuid RosterSnapshotId,
    string RosterContentSha256, ActorReference Actor, DateTimeOffset AmendedAt,
    NativeFactReference? WorkforceFact = null);
