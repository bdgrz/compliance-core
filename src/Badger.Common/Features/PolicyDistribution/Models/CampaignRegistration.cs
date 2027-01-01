using Cntryl.Portia;
using Badger.Features.Evidence.Models;
namespace Badger.Features.PolicyDistribution.Models;

/// <summary>The launched campaign, its frozen audience size and its logical revision.</summary>
public sealed record CampaignRegistration(Uuid CampaignId, int AudienceCount, long Revision);
