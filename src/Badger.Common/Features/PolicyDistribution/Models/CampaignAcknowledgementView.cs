using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.PolicyDistribution.Models;

public sealed record CampaignAcknowledgementView(Uuid AcknowledgementId, Uuid PersonId,
    long PolicyVersion, string ContentSha256, string AcknowledgementText,
    ActorReference Performer, ActorReference Recorder, bool RecordedOnBehalf,
    DateTimeOffset AcknowledgedAt);
