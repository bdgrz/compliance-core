using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.PolicyDistribution.Models;

public sealed record CampaignWaiverView(Uuid WaiverId, Uuid PersonId, string Reason,
    DateOnly ExpiresOn, ActorReference Approver, DateTimeOffset ApprovedAt);
