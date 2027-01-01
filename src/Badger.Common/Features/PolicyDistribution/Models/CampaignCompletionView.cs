using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Operations.Models;
namespace Badger.Features.PolicyDistribution.Models;

public sealed record CampaignCompletionView(Uuid CompletionId, Uuid PersonId,
    long RequirementVersion, DateOnly CompletedOn, string Source, string EvidenceReference,
    ActorReference Recorder, DateTimeOffset RecordedAt);
